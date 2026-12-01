using System.Globalization;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Resources;
using Cosmoteer.Ships.Crew.Jobs;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Ships.Statuses;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Missions.Mechanics;

/// <summary>
/// Entry point of the mechanics missions (spec 130 to 139). Mission content is rules in mod/missions/mechanics;
/// the C# part is the objective types, the spawn chances from the tunables and the autotest commands.
/// </summary>
public static class MechanicsArea
{
    /// <summary>One mission kind: the autotest name, the metatype, the spawner group tag and its spawn chance tunable.</summary>
    public sealed record Kind(string Name, string Metatype, Func<MechanicsTunables, float> Chance)
    {
        public string GroupTag => $"hc_mech_{Name}";
    }

    public static readonly Kind[] Kinds =
    [
        new("siege", "HotCargoDroneSiege", t => t.DroneSiegeChance),
        new("prototype", "HotCargoPrototype", t => t.PrototypeChance),
        new("sunmining", "HotCargoSunMining", t => t.SunMiningChance),
        new("tow", "HotCargoSalvageRights", t => t.TowChance),
        new("capture", "HotCargoCapture", t => t.CaptureChance),
        new("survey", "HotCargoSurvey", t => t.SurveyChance),
        new("guard", "HotCargoClaimJumpers", t => t.MiningGuardChance),
        new("listening", "HotCargoListeningPost", t => t.ListeningPostChance),
        new("miningescort", "HotCargoMiningEscort", t => t.MiningEscortChance),
    ];

    static readonly ID<ResourceRules> OreId = new("yarden_zamir.helion_ore");
    static readonly ID<SimObjectSpawner> SunOreTag = new("hc_sun_ore");
    static readonly ID<SimObjectSpawner> SunTag = new("sun");

    public static void Register()
    {
        foreach (var kind in Kinds)
        {
            var id = new ID<MissionMetatype>(kind.Metatype);
            Autotest.Fields[$"mech_offers_{kind.Name}"] = () => MissionArea.Offers(RequireSim()).Count(m => m.MetatypeID.Equals(id));
            Autotest.Fields[$"mech_active_{kind.Name}"] = () => RequireRun().Mode.Missions.Count(m => m.MetatypeID.Equals(id) && m.Completion == CompletionState.InProgress);
            // Completion of the last accepted mission of the kind: 0 in progress, 1 completed, 2 failed. The game drops failed missions from the log,
            // so the test keeps the mission object. A mission waits in progress for its rewards after the main goal completes.
            Autotest.Fields[$"mech_state_{kind.Name}"] = () => (int)Accepted(kind).Completion;
            Autotest.Fields[$"mech_goal_{kind.Name}"] = () => (int)Goal(Accepted(kind)).Completion;
        }
        Autotest.Commands["mech_generate"] = TestGenerate;
        // mech_set <MechanicsTunables field> <value>: changes a live tunable for this run (spawn chances apply from the next system). Test only.
        Autotest.Commands["mech_set"] = arg => Autotest.SetField(RequireRun().T.Mechanics, arg);
        // mech_hold_set <Siege|Scan> <HoldOutTunables field> <value>: changes a hold-out profile tunable for this run. Test only.
        Autotest.Commands["mech_hold_set"] = arg =>
        {
            var parts = arg.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) throw new InvalidOperationException("mech_hold_set needs: profile field value");
            var t = RequireRun().T.Mechanics;
            var profile = Enum.Parse<HoldOutProfile>(parts[0], ignoreCase: true) switch
            {
                HoldOutProfile.Siege => t.Siege,
                HoldOutProfile.Scan => t.Scan,
                var other => throw new InvalidOperationException($"unknown hold-out profile {other}"),
            };
            Autotest.SetField(profile, parts[1]);
        };
        // Placement census (spec 105 smaller systems): asteroid fields that Claim Jumpers can use, mission objects outside the
        // gate ring, and a log line per kind with its offers and object distances.
        Autotest.Fields["mech_asteroid_fields"] = () => Tagged(MissionArea.ExistingSpawnTags(RequireSim()), "asteroid_field_poi").Count;
        Autotest.Fields["mech_beyond_gates"] = () => Census(log: false);
        Autotest.Commands["mech_census"] = _ => Census(log: true);
        Autotest.Commands["mech_accept"] = arg => _accepted.Add((Find(arg), MissionArea.AcceptOffer(Find(arg).Metatype)));
        Autotest.Commands["mech_expire"] = TestExpire;
        // mech_offer_goto <kind>: the players next to the station that offers that kind (then "comms open" opens it). Screenshots.
        Autotest.Commands["mech_offer_goto"] = arg =>
        {
            var id = new ID<MissionMetatype>(Find(arg.Trim()).Metatype);
            var sim = RequireSim();
            var station = Cosmoteer.Ships.Special.SpaceStation.GetStations(sim, onlyOperating: false)
                .Where(st => (st.GetProvidedMissions() ?? []).Any(m => m.MetatypeID.Equals(id))).Select(st => (Cosmoteer.Ships.Special.MetaSpaceStation?)st).FirstOrDefault()
                ?? throw new InvalidOperationException($"no station offers {arg.Trim()}");
            MissionArea.TeleportPlayers(Autotest.ClearSpotNear(sim, station.DetWorldCenter, 1000f, 200f));
        };
        Autotest.Fields["mech_chance_siege"] = () => MissionArea.FindGroup(RequireSim(), Find("siege").GroupTag).SpawnChance;

        // Hold-outs (spec 132, 137).
        Autotest.Commands["mech_hold_goto"] = _ => MissionArea.TeleportPlayers(Hold().Target.DetLocation() ?? throw new InvalidOperationException("hold-out target is not in this system"));
        Autotest.Commands["mech_hold_skip"] = arg => Hold().GuardedSeconds += double.Parse(arg, CultureInfo.InvariantCulture);
        Autotest.Commands["mech_hold_kill"] = _ => RemoveShip(Hold().Target.TargetShip ?? throw new InvalidOperationException("hold-out target is not live"));
        // Spec 141. mech_leave <kind>: a click on the leave line of the latest mission of the kind, as a player clicks it (it opens the
        // confirm dialog; "jw_answer yes|no" presses its buttons). mech_leave_dialogs counts the dialogs it opened. mech_leave_now: the
        // confirmed leave as the MP input, without the dialog.
        Autotest.Commands["mech_leave"] = arg => LeaveLine(Find(arg.Trim())).OnFocused!(RequireRun().Game);
        Autotest.Fields["mech_leave_dialogs"] = () => LeaveEarly.DialogsShown;
        Autotest.Fields["mech_leave_open"] = () => LeaveEarly.OpenDialogText is null ? 0 : 1;
        // mech_leave_lines: missions in progress in the log that show a leave line now.
        Autotest.Fields["mech_leave_lines"] = () => RequireRun().Mode.Missions.Count(m => m.Completion == CompletionState.InProgress && LeaveLines(m).Count > 0);
        Autotest.Commands["mech_leave_now"] = arg =>
        {
            RequireRun().Game.NetManager.EnqueueInput(new LeaveEarlyInput(Accepted(Find(arg.Trim())).MissionID));
            Autotest.Wait(1);
        };
        Autotest.Commands["mech_order"] = arg =>
        {
            var o = Hold();
            o.Order(RequireSim(), Enum.Parse<HoldOutOrder>(arg, ignoreCase: true), RequireRun().Game.LocalPlayerIndex);
            Autotest.Wait(1);
        };
        Autotest.Commands["mech_scan_range"] = _ =>
        {
            var o = Hold();
            Vector2 b = o.BaseLocation ?? throw new InvalidOperationException("hold-out has no base");
            Ship scout = o.Target.TargetShip ?? throw new InvalidOperationException("scout is not live; run mech_hold_goto and wait");
            Vector2 away = scout.DetWorldCenter - b;
            Vector2 at = b + away / away.Length * (TunablesFor(RequireRun().Game).ScanRange - 500f);
            Autotest.Teleport(scout, at);
            MissionArea.TeleportPlayers(at);
        };
        Autotest.Fields["mech_hold_phase"] = () => (int)Hold().Phase;
        Autotest.Fields["mech_hold_pay"] = () => Hold().PayFactor;
        Autotest.Fields["mech_hold_earned"] = () => Hold().EarnedFraction(RequireRun().Game);
        Autotest.Fields["mech_hold_settled"] = () => Hold().Settled ?? -1f;
        Autotest.Fields["mech_reward_money"] = () => Hold().Mission?.Rewards.OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>().Sum(m => m.Money) ?? -1;
        Autotest.Fields["mech_hold_seconds"] = () => Hold().GuardedSeconds;
        Autotest.Fields["mech_hold_guarded"] = () => Hold().Guarded ? 1 : 0;
        Autotest.Fields["mech_hold_tier"] = () => Hold().Tier;
        Autotest.Fields["mech_hold_focus"] = () => MissionFocus.CanFocus(RequireRun().Game, Hold().Target) ? 1 : 0;
        Autotest.Fields["mech_wave_ships"] = () => Hold() is var o && o.WaveAllegiance != 0
            ? SimQueries.TaggedShips(RequireSim(), o.WaveTag).Count(s => s.PlayerIndex == o.WaveAllegiance) : 0;
        // Spec 137: live wave ships whose attack command targets the hold-out target, and the target's health in percent.
        Autotest.Fields["mech_wave_on_target"] = () =>
        {
            var o = Hold();
            Ship? target = o.Target.TargetShip;
            return target is null ? 0 : SimQueries.TaggedShips(RequireSim(), o.WaveTag)
                .Count(t => t.Live?.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.AttackCommand a && a.Target == target);
        };
        Autotest.Fields["mech_hold_health"] = () =>
            100f * Hunters.HunterOrders.HealthFraction(Hold().Target.TargetShip ?? throw new InvalidOperationException("hold-out target is not live"));
        Autotest.Fields["mech_waves_vs_player"] = () =>
        {
            var o = Hold();
            var sim = RequireSim();
            return SimQueries.TaggedShips(sim, o.WaveTag).Count(s => sim.RequireGame().HumanPlayersIndexes.All(h => sim.Mode.AreEnemies(s.PlayerIndex, h)));
        };

        // Mining Escort (spec 1860 to 1867). mech_mine_goto: the players next to the miner. mech_mine_ready: the "Ready" pick as the
        // shared choice input. mech_mine_field: the miner and the players at the field. mech_mine_drop <n>: n units of the miner's ore
        // loose next to the miner, as a player drops them. mech_mine_dock: the miner next to the station.
        Autotest.Commands["mech_mine_goto"] = _ => MissionArea.TeleportPlayers(Miner().Escort.DetLocation() ?? throw new InvalidOperationException("miner is not in this system"));
        Autotest.Commands["mech_mine_ready"] = _ =>
        {
            RequireRun().Game.NetManager.EnqueueInput(EscortHail.Pick(Miner().Escort.ShipID));
            Autotest.Wait(2);
        };
        Autotest.Commands["mech_mine_field"] = _ =>
        {
            var o = Miner();
            Ship miner = o.Escort.TargetShip ?? throw new InvalidOperationException("miner is not live");
            var sim = RequireSim();
            Autotest.Teleport(miner, Autotest.ClearSpotNear(sim, o.Field, 0f, miner.WorldBoundingRadius));
            MissionArea.TeleportPlayers(miner.DetWorldCenter + new Vector2(0f, 600f));
        };
        Autotest.Commands["mech_mine_drop"] = arg =>
        {
            var o = Miner();
            Ship miner = o.Escort.TargetShip ?? throw new InvalidOperationException("miner is not live");
            SimQueries.DropLoose(RequireSim(), miner.DetWorldCenter, miner.WorldBoundingRadius + 100f, o.Ore, int.Parse(arg, CultureInfo.InvariantCulture));
        };
        // mech_mine_diag <label>: one log line with the miner's order, rock, salvage jobs, weapons (target, toggles), pickup jobs, crew jobs and loose ore near.
        Autotest.Commands["mech_mine_diag"] = label =>
        {
            var o = Miner();
            MinerDiag("MINERDIAG", label, o.Escort.TargetShip ?? throw new InvalidOperationException("miner is not live"), o.Rock, $"{o.Mined}/{o.Goal}");
        };
        // mech_mine_skipped_pois: POIs with the field tag that the last Mining Escort offer skipped for their type (graveyards, spec 1860).
        Autotest.Fields["mech_mine_skipped_pois"] = () => MiningEscortObjective.LastSkippedPois;
        // mech_mine_skip_gap: ship graveyards (POIs with the field tag of type poi_graveyard) in this system minus the POIs that the last
        // offer skipped. Expect 0: the offer skips every graveyard and nothing else, in any test world.
        Autotest.Fields["mech_mine_skip_gap"] = () =>
        {
            var sim = RequireSim();
            var tag = new ID<SimObjectSpawner>("asteroid_field_poi");
            int graveyards = MissionArea.ExistingSpawnTags(sim).TryGetValue(tag, out var pois)
                ? pois.Count(p => p.UniqueID is { } id && sim.Doodads[id]?.Rules.ID.ToString() == "cosmoteer.poi_graveyard")
                : 0;
            return graveyards - MiningEscortObjective.LastSkippedPois;
        };
        // mech_mine_away <distance>: the miner and the players this far from the field center. mech_mine_rock_in_field: 1 when the miner's
        // next rock is inside its field and out of the heat (spec 1862), 0 when it picks another rock, -1 when it has none.
        Autotest.Commands["mech_mine_away"] = arg =>
        {
            var o = Miner();
            Ship miner = o.Escort.TargetShip ?? throw new InvalidOperationException("miner is not live");
            var sim = RequireSim();
            var spot = o.Field + new Vector2(float.Parse(arg, CultureInfo.InvariantCulture), 0f);
            Autotest.Teleport(miner, Autotest.ClearSpotNear(sim, spot, 0f, miner.WorldBoundingRadius));
            MissionArea.TeleportPlayers(miner.DetWorldCenter + new Vector2(0f, 600f));
        };
        Autotest.Fields["mech_mine_rock_in_field"] = () =>
        {
            var o = Miner();
            Ship miner = o.Escort.TargetShip ?? throw new InvalidOperationException("miner is not live");
            if (o.Rock(miner) is not { } rock) return -1;
            bool inField = rock.Center.DistanceTo(o.Field) <= o.FieldSize;
            Log.Info($"AUTOTEST miner rock {rock.Id} at {rock.Center} ({rock.Center.DistanceTo(o.Field):0} from the field center, radius {o.FieldSize:0}), miner {miner.DetWorldCenter.DistanceTo(o.Field):0} from it");
            return inField && !Worlds.HeatZone.Touches(Worlds.HeatZone.Suns(RequireSim()), new Circle(rock.Center, rock.Radius)) ? 1 : 0;
        };
        // mech_mine_block <sun|pirate|wanderer>: the field pick of the rules (spec 1860) on the field of the latest Mining Escort. Unblocked it
        // picks the field (the control). sun: a test sun whose heat zone reaches 500 into the field; not picked. pirate: a hostile ship
        // with a spawn tag of the field's own group, at 80 % of its radius; not picked. wanderer: a hostile ship without such a tag at the
        // same place; still picked.
        Autotest.Commands["mech_mine_block"] = arg =>
        {
            var o = Miner();
            var sim = RequireSim();
            var spawner = MiningSpawner(sim);
            var field = new Circle(o.Field, o.FieldSize);
            Log.Info($"AUTOTEST field own ship tags: [{string.Join(" ", spawner.OwnShipTags(sim).Order())}]");
            Autotest.Check(spawner.PickField(sim, [field]) is not null, $"unblocked, the field at {o.Field} is picked");
            Ship? hostile = null;
            switch (arg)
            {
                case "sun":
                    Worlds.HeatZone.TestSuns.Add(new(o.Field + new Vector2(o.FieldSize + 1000f, 0f), 500f, 1500f));
                    break;
                case "pirate" or "wanderer":
                    int enemy = ((CareerSimModeManager)sim.Mode).AllocUniquePlayerIndex();
                    float at = o.FieldSize * 0.8f;
                    var tag = arg == "pirate" ? spawner.OwnShipTags(sim).Order().First() : new ID<SimObjectSpawner>("hc_test_wanderer");
                    WaveSpawns.Spawn(sim, o.Field, 0f, 1, 1, RequireRun().T.Mechanics.MiningEscort.ShipTags, enemy, tag, at, at);
                    hostile = sim.Ships.Single(s => s.Metadata.PlayerIndex == enemy);
                    break;
                default:
                    throw new InvalidOperationException($"mech_mine_block needs sun, pirate or wanderer, not '{arg}'");
            }
            try
            {
                bool picked = spawner.PickField(sim, [field]) is not null;
                bool want = arg == "wanderer";
                Autotest.Check(picked == want, $"with a {arg}, the field at {o.Field} is {(want ? "" : "not ")}picked");
            }
            finally
            {
                Worlds.HeatZone.TestSuns.Clear();
                if (hostile is not null) sim.Ships.Remove(hostile, dispose: true, handleLostShip: false);
            }
        };
        // mech_mine_set <MiningEscortTunables field> <value>: changes a Mining Escort tunable for this run. Test only.
        Autotest.Commands["mech_mine_set"] = arg => Autotest.SetField(RequireRun().T.Mechanics.MiningEscort, arg);
        Autotest.Commands["mech_mine_dock"] = _ =>
        {
            var o = Miner();
            Ship miner = o.Escort.TargetShip ?? throw new InvalidOperationException("miner is not live");
            // The station can still be in stasis: use its place. ClearSpotNear moves the spot off its hull; the miner flies the rest.
            Vector2 station = o.Station.DetLocation() ?? throw new InvalidOperationException("station is not in this system");
            var sim = RequireSim();
            Autotest.Teleport(miner, Autotest.ClearSpotNear(sim, station, 1000f + miner.WorldBoundingRadius, miner.WorldBoundingRadius));
            MissionArea.TeleportPlayers(miner.DetWorldCenter + new Vector2(0f, 600f));
        };
        // mech_mine_collect: the payment input at the miner's station, like the station's receive payment button. mech_mine_kill: removes the miner.
        Autotest.Commands["mech_mine_collect"] = _ =>
        {
            var o = Miner();
            Ship station = o.Station.TargetShip ?? throw new InvalidOperationException("station is not live");
            RequireRun().Game.NetManager.EnqueueInput(new Cosmoteer.Modes.Career.Comms.CommMissionsTab.MPMissionPaymentInput(station, o.Mission ?? throw new InvalidOperationException("objective has no mission")));
            Autotest.Wait(2);
        };
        // mech_mine_camera <size>: centers the camera on the miner, this many units wide (screenshots).
        Autotest.Commands["mech_mine_camera"] = arg =>
        {
            Ship miner = Miner().Escort.TargetShip ?? throw new InvalidOperationException("miner is not live");
            var view = RequireRun().Game.Sim.Camera.ViewController;
            view.ClearFocus(clearFramesOfReferenceAndRotation: true);
            view.FRLocation = miner.WorldCenter;
            Autotest.FitCamera(RequireSim(), float.Parse(arg, CultureInfo.InvariantCulture));
        };
        Autotest.Commands["mech_mine_kill"] = _ => RemoveShip(Miner().Escort.TargetShip ?? throw new InvalidOperationException("miner is not live"));
        // mech_mine_mark: remembers the ore count; mech_mine_gain is the ore counted since.
        Autotest.Commands["mech_mine_mark"] = _ => _markedOre = Miner().Mined;
        Autotest.Fields["mech_mine_gain"] = () => Miner().Mined - _markedOre;
        Autotest.Fields["mech_mine_phase"] = () => (int)Miner().Phase;
        Autotest.Fields["mech_mine_hailed"] = () => Miner().Hailed ? 1 : 0;
        Autotest.Fields["mech_mine_ore"] = () => Miner().Mined;
        Autotest.Fields["mech_mine_goal"] = () => Miner().Goal;
        Autotest.Fields["mech_mine_waves"] = () => Miner().WavesSent;
        Autotest.Fields["mech_mine_raiders"] = () => Miner() is var o && o.WaveAllegiance != 0
            ? SimQueries.TaggedShips(RequireSim(), MiningEscortObjective.WaveTag).Count(s => s.PlayerIndex == o.WaveAllegiance) : 0;
        // Open salvage orders of the miner (its mining laser's jobs) and loose ore of its type in the system.
        Autotest.Fields["mech_mine_salvage"] = () => Miner().Escort.TargetShip?.Resources.GetSalvageJobs(Cosmoteer.Game.Multiplayer.MPValueType.Confirmed).Count() ?? -1;
        Autotest.Fields["mech_mine_loose"] = () =>
        {
            var sim = RequireSim();
            var ore = Miner().Ore;
            int n = 0;
            for (int i = 0; i < sim.Nuggets.Count; i++) if (sim.Nuggets[i].ResourceType == ore) n += sim.Nuggets[i].Quantity;
            return n;
        };

        // Claim Jumpers (spec 137). mech_claim_goto: the players next to the barge, on guard. mech_claim_away <distance>: the players this far
        // from the barge's hull. mech_claim_clear: removes the live raiders, as the guards kill them. mech_claim_kill: removes the barge.
        Autotest.Commands["mech_claim_goto"] = _ =>
            MissionArea.TeleportPlayers(Autotest.ClearSpotNear(RequireSim(), Claim().Barge.DetLocation() ?? throw new InvalidOperationException("barge is not in this system"), 500f, 200f));
        Autotest.Commands["mech_claim_away"] = arg =>
        {
            var barge = ClaimBarge();
            float d = float.Parse(arg, CultureInfo.InvariantCulture);
            MissionArea.TeleportPlayers(Autotest.ClearSpotNear(RequireSim(), barge.DetWorldCenter, barge.WorldBoundingRadius + d, 200f));
        };
        Autotest.Commands["mech_claim_clear"] = _ =>
        {
            var o = Claim();
            foreach (var r in SimQueries.TaggedShips(RequireSim(), ClaimJumpersObjective.WaveTag).Where(r => r.PlayerIndex == o.WaveAllegiance && r.Live is not null).ToList())
                RemoveShip(r.Live!);
        };
        Autotest.Commands["mech_claim_kill"] = _ => RemoveShip(ClaimBarge());
        // mech_claim_camera <size>: centers the camera on the barge's place (also in stasis), this many units wide (screenshots, UI only).
        Autotest.Commands["mech_claim_camera"] = arg =>
        {
            var at = Claim().Barge.DetLocation() ?? throw new InvalidOperationException("barge is not in this system");
            Autotest.Commands["camera"](string.Create(CultureInfo.InvariantCulture, $"{at.X} {at.Y} {arg.Trim()}"));
        };
        // mech_claim_set <ClaimJumpersTunables field> <value>: changes a Claim Jumpers tunable for this run. Test only.
        Autotest.Commands["mech_claim_set"] = arg => Autotest.SetField(RequireRun().T.Mechanics.ClaimJumpers, arg);
        // mech_claim_fire <parts>: stray hits set this many parts of the barge on fire at full fire strength (vanilla cosmoteer.fire), spread
        // from nose to tail. mech_claim_fires counts the burning cells; mech_claim_health is the barge's health in percent.
        Autotest.Commands["mech_claim_fire"] = arg =>
        {
            var barge = ClaimBarge();
            int n = int.Parse(arg, CultureInfo.InvariantCulture);
            var fire = Cosmoteer.GameApp.Rules.Statuses[new ID<Cosmoteer.Ships.Statuses.StatusType>("cosmoteer.fire")];
            var parts = barge.Parts.OrderBy(p => p.Location.Y).ThenBy(p => p.Location.X).ToList();
            for (int i = 0; i < n; i++)
                foreach (var cell in parts[i * parts.Count / n].PhysicalRect)
                    barge.Statuses.ApplyStatus(fire, cell, -1f, 75f, null, null, null);
            _maxFoam = 0;
            Log.Info($"AUTOTEST barge fire on {n} parts: {barge.Statuses.GetStatusCount(fire)} burning cells, crew {barge.Crew.Assigned.Count}");
        };
        Autotest.Fields["mech_claim_fires"] = () =>
        {
            var barge = ClaimBarge();
            // Vanilla crew deliver foam to a burning cell (statuses/fire/fire.rules DeliveryHitEffects: cosmoteer.fire_foam). Its peak since
            // mech_claim_fire shows that the crew fought the fire, not that it died alone.
            _maxFoam = Math.Max(_maxFoam, barge.Statuses.GetStatusCount(Cosmoteer.GameApp.Rules.Statuses[new ID<Cosmoteer.Ships.Statuses.StatusType>("cosmoteer.fire_foam")]));
            return barge.Statuses.GetStatusCount(Cosmoteer.GameApp.Rules.Statuses[new ID<Cosmoteer.Ships.Statuses.StatusType>("cosmoteer.fire")]);
        };
        Autotest.Fields["mech_claim_foam"] = () => _maxFoam;
        // mech_claim_diag <label>: one log line with the barge's fire, foam, extinguisher stock, crew jobs and AI.
        Autotest.Commands["mech_claim_diag"] = label =>
        {
            var barge = ClaimBarge();
            StatusType S(string id) => Cosmoteer.GameApp.Rules.Statuses[new ID<StatusType>(id)];
            var ext = new ID<ResourceRules>("fire_extinguisher");
            string jobs = string.Join(",", barge.Crew.Assigned.GroupBy(c => c.Job?.GetType().Name ?? "none").OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
            var o = Claim();
            MinerDiag("CLAIMWORK", label, barge, b => MinerWork.Rock(b, o.Ore, new Circle(o.Field, o.FieldSize)), $"{o.Mined}/{o.Goal} guarded={o.Guarded} raiders={SimQueries.TaggedShips(RequireSim(), ClaimJumpersObjective.WaveTag).Count(r => r.PlayerIndex == o.WaveAllegiance && o.WaveAllegiance != 0)}");
            Log.Info($"AUTOTEST CLAIMDIAG {label}: fire {barge.Statuses.GetStatusCount(S("cosmoteer.fire"))} foam {barge.Statuses.GetStatusCount(S("cosmoteer.fire_foam"))} " +
                     $"extinguisher {barge.Resources.GetResourceTotal(ext, includeStored: true, includeCarried: true)} crew [{jobs}] ai={barge.AI?.Rules.ID} " +
                     $"player={barge.Metadata.PlayerIndex} health={100f * Hunters.HunterOrders.HealthFraction(barge):0}");
        };
        Autotest.Fields["mech_claim_crew"] = () => ClaimBarge().Crew.Assigned.Count;
        Autotest.Fields["mech_claim_health"] = () => 100f * Hunters.HunterOrders.HealthFraction(ClaimBarge());
        Autotest.Fields["mech_claim_ore"] = () => Claim().Mined;
        Autotest.Fields["mech_claim_goal"] = () => Claim().Goal;
        Autotest.Fields["mech_claim_waves"] = () => Claim().WavesSent;
        Autotest.Fields["mech_claim_guarded"] = () => Claim().Guarded ? 1 : 0;
        Autotest.Fields["mech_claim_settled"] = () => Claim().Settled ?? -1f;
        Autotest.Fields["mech_claim_earned"] = () => Claim().EarnedFraction(RequireRun().Game);
        Autotest.Fields["mech_claim_raiders"] = () => Claim() is var o && o.WaveAllegiance != 0
            ? SimQueries.TaggedShips(RequireSim(), ClaimJumpersObjective.WaveTag).Count(s => s.PlayerIndex == o.WaveAllegiance) : 0;
        // mech_claim_raiders_diag <label>: one log line per live raider with each gate of the vanilla target pick against the barge
        // (AIAggroEnemiesModule.FindBestTarget): enemies, AllowAIToAttack, in the raider's sight or radar circle, seen by its player,
        // the module's target and the raider's order. Reads only (test diagnostics).
        Autotest.Commands["mech_claim_raiders_diag"] = label =>
        {
            var o = Claim();
            var sim = RequireSim();
            Ship? barge = o.Barge.TargetShip;
            foreach (var r in SimQueries.TaggedShips(sim, ClaimJumpersObjective.WaveTag).Where(r => r.PlayerIndex == o.WaveAllegiance))
            {
                if (r.Live is not { } ship || barge is null)
                {
                    Log.Info($"AUTOTEST RAIDER {label}: {r.Id} live={r.Live is not null} barge={barge is not null}");
                    continue;
                }
                var aggro = ship.AI?.StrategyModules.OfType<Cosmoteer.Ships.AI.StrategyModules.AIAggroEnemiesModule>().FirstOrDefault();
                var cmd = ship.Commands.CurConfirmedCommand;
                string target = cmd is Cosmoteer.Ships.Commands.IAttackCommand a ? a.Target?.Metadata.PlainShipName ?? "none" : "-";
                float sight = ship.Sensors.DetWorldSightCircle.Radius, radar = ship.Sensors.DetWorldRadarCircle.Radius;
                float gap = ship.DetWorldBoundingCircle.DistanceTo(barge.DetWorldBoundingCircle);
                Log.Info($"AUTOTEST RAIDER {label}: {ship.Metadata.PlainShipName} cmd={cmd?.GetType().Name ?? "none"} target={target} " +
                         $"aggroTarget={aggro?._target?.Metadata.PlainShipName ?? "none"} modules=[{string.Join(",", ship.AI?.StrategyModules.Select(m => m.GetType().Name) ?? [])}] " +
                         $"enemies={ship.IsEnemiesWith(barge)} allow={sim.Mode.AllowAIToAttack(ship, barge)} gap={gap:0} sight={sight:0} radar={radar:0} " +
                         $"seen={barge.IsWithinSightOfPlayer(ship.Metadata.PlayerIndex)} onRadar={barge.IsWithinRadarOfPlayer(ship.Metadata.PlayerIndex)} " +
                         $"origin={ship.DetWorldCenter.DistanceTo(ship.AI?.PreferredOrigin ?? ship.DetWorldCenter):0} speed={(ship.Physics.Body?.LinearVelocity.Length() ?? 0f):0} " +
                         $"ftl={ship.Renderer.IsDoingFtlAnimation} crew={ship.Crew.Assigned.Count} junk={ship.IsJunk} " +
                         $"active=[{string.Join(",", ship.AI?.StrategyModules.Where(m => m.GetType().GetProperty("Active")?.GetValue(m) is true).Select(m => m.GetType().Name) ?? [])}] " +
                         $"fp={HotCargo.Ai.Firepower.Of(ship):0} bargeFp={HotCargo.Ai.Firepower.Of(barge):0}");
            }
        };
        // Raiders whose attack command targets the barge.
        Autotest.Fields["mech_claim_on_barge"] = () =>
        {
            var barge = Claim().Barge.TargetShip;
            return barge is null ? 0 : SimQueries.TaggedShips(RequireSim(), ClaimJumpersObjective.WaveTag)
                .Count(t => t.Live?.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.AttackCommand a && a.Target == barge);
        };
        // mech_trade_census: logs, for each vanilla built-in ship with the trade tag (the old Claim Jumpers barge pool), its crew and its
        // fire extinguishers. Fire needs the extinguisher part: crew fetch the foam from it (vanilla statuses/fire/fire.rules ResourceSink).
        Autotest.Commands["mech_trade_census"] = _ =>
        {
            var trade = new ID<Cosmoteer.Data.BuiltinShipTag>("trade");
            var extinguisher = new ID<Cosmoteer.Ships.Parts.PartRules>("cosmoteer.fire_extinguisher");
            int ships = 0, without = 0;
            foreach (var rules in Cosmoteer.GameApp.Rules.BuiltinShips.Where(b => b.Tags?.Contains(trade) == true).OrderBy(b => b.ID.ToString()))
            {
                var ship = rules.File.LoadShipBlueprints();
                int count = ship.BlueprintParts.Count(p => p.Rules.ID == extinguisher);
                ships++;
                if (count == 0) without++;
                Log.Info($"AUTOTEST TRADE {rules.ID} tier {rules.Tier}: extinguishers {count}, crew {ship.Crew.TotalCrewCapacity}");
            }
            Log.Info($"AUTOTEST TRADE census: {without} of {ships} trade ships have no fire extinguisher");
        };

        // Prototype (spec 133).
        Autotest.Commands["mech_proto_goto"] = _ => MissionArea.TeleportPlayers(Proto().Holder.Location(RequireSim()) ?? throw new InvalidOperationException("carrier is not in this system"));
        Autotest.Commands["mech_proto_break"] = arg => { var core = Core(out var holder); core.OnHit(core.Health); };
        // mech_proto_wreck: moves the players out of recover range of the core, then wrecks the carrier. So a wreck alone does not
        // complete the objective: the players must come alongside again (mech_proto_near). Without the move, the result depends on
        // whether the carrier's AI flew away from the players in the seconds before.
        Autotest.Commands["mech_proto_wreck"] = arg =>
        {
            var core = Core(out var holder);
            var sim = RequireSim();
            var ship = SimQueries.FirstHumanShip(sim) ?? throw new InvalidOperationException("no human ship");
            MissionArea.TeleportPlayers(Autotest.ClearSpotNear(sim, holder.DetTransformPointToWorld(core.LocalCenter), 3000f, ship.DetWorldBoundingCircle.Radius));
            Wreck(holder);
        };
        Autotest.Commands["mech_proto_surrender"] = arg => { Core(out var holder); ((CareerSimModeManager)RequireSim().Mode).SurrenderedAIs.Add(holder.UniqueID); Autotest.Wait(1); };
        Autotest.Commands["mech_proto_near"] = _ => MissionArea.TeleportPlayers(Proto().LastCoreLocation ?? throw new InvalidOperationException("core is not installed"));
        Autotest.Fields["mech_proto_core"] = () => Proto() is { CoreCell: not null } && TryCore() is not null ? 1 : 0;
        // Spec 1108. mech_proto_cut: breaks every part next to the core, so the core floats off as its own piece, like a cut. Field
        // mech_proto_piece is 1 while the core sits on a junk piece of at most 4 parts. mech_proto_salvage: salvage damage on the core until
        // it goes, like a salvage beam (vanilla DamageType.Salvage). mech_proto_loose: 1 while the core is loose cargo (a test
        // picks it up with ev_collect, as for every loose mission item).
        Autotest.Commands["mech_proto_cut"] = _ =>
        {
            var core = Core(out var holder);
            var cells = core.PhysicalRect.ToHashSet();
            bool Next(IntVector2 c) => cells.Contains(c + new IntVector2(1, 0)) || cells.Contains(c - new IntVector2(1, 0)) || cells.Contains(c + new IntVector2(0, 1)) || cells.Contains(c - new IntVector2(0, 1));
            var around = holder.Parts.Where(p => p != core && p.PhysicalRect.Any(Next)).ToList();
            foreach (var p in around) p.Health = 0;
            Log.Info($"AUTOTEST prototype core cut off: {around.Count} parts around it broke");
        };
        Autotest.Fields["mech_proto_piece"] = () => TryCore() is not null && Proto().Holder.Live(RequireSim()) is { IsJunk: true } piece && piece.Parts.Count <= 4 ? 1 : 0;
        Autotest.Commands["mech_proto_salvage"] = _ =>
        {
            var core = Core(out Ship _);
            for (int i = 0; i < 20 && core.Health > 0; i++) core.OnHit(core.Health, Cosmoteer.DamageType.Salvage);
        };
        Autotest.Fields["mech_proto_loose"] = () => Proto().Loose ? 1 : 0;
        // mech_proto_camera <size>: the camera on the core, or on the loose core item (screenshots, UI only).
        Autotest.Commands["mech_proto_camera"] = arg =>
        {
            var o = Proto();
            var at = o.Loose ? o.GetAreaLocation(RequireRun().Game)?.Center : o.LastCoreLocation;
            var c = at ?? throw new InvalidOperationException("the core has no place here");
            Autotest.Commands["camera"](string.Create(CultureInfo.InvariantCulture, $"{c.X} {c.Y} {arg.Trim()}"));
        };
        // Spec 1973. mission_parts: parts with the tag hc_mission_only; mission_parts_buildable: those of them that the build menu offers
        // (vanilla IsBuildable). part_buildable_set <part ID> on|off and part_check: break the rule on purpose, then run the check again
        // (test only; it changes shared rules objects).
        static IEnumerable<PartRules> MissionParts() => Cosmoteer.GameApp.Rules.Ships.SelectMany(s => s.Parts).DistinctBy(p => p.ID)
            .Where(p => p.TypeCategories?.Contains(new ID<Cosmoteer.Ships.Parts.PartCategory>("hc_mission_only")) == true);
        Autotest.Fields["mission_parts"] = () => MissionParts().Count();
        Autotest.Fields["mission_parts_buildable"] = () => MissionParts().Count(p => p.IsBuildable);
        Autotest.Commands["part_buildable_set"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in Cosmoteer.GameApp.Rules.Ships.SelectMany(s => s.Parts).Where(r => r.ID.ToString() == p[0])) part.IsBuildable = p[1] == "on";
        };
        Autotest.Commands["part_check"] = _ => Dev.Invariants.MissionPartsNotBuildable(force: true);

        // Tow (spec 134).
        Autotest.Commands["mech_tow_goto"] = _ => MissionArea.TeleportPlayers(Tow().Hulk.Location(RequireSim()) ?? throw new InvalidOperationException("hulk is not in this system"));
        Autotest.Commands["mech_tow_deliver"] = _ => TestTowDeliver();
        Autotest.Commands["mech_tow_remove"] = _ => RemoveShip(Tow().Hulk.Live(RequireSim()) ?? throw new InvalidOperationException("hulk is not live"));
        Autotest.Fields["mech_tow_junk"] = () => Tow().Hulk.Live(RequireSim()) is { IsJunk: true } ? 1 : 0;

        // Capture (spec 135).
        Autotest.Commands["mech_capture_goto"] = _ => MissionArea.TeleportPlayers(Capture().Target.Location(RequireSim()) ?? throw new InvalidOperationException("capture target is not in this system"));
        Autotest.Commands["mech_capture_surrender"] = _ => ((CareerSimModeManager)RequireSim().Mode).SurrenderedAIs.Add(Capture().Target.ShipId);
        Autotest.Commands["mech_capture_claim"] = _ => TestClaim();
        Autotest.Commands["mech_capture_remove"] = _ => RemoveShip(Capture().Target.Live(RequireSim()) ?? throw new InvalidOperationException("capture target is not live"));
        Autotest.Fields["mech_capture_hostile"] = () => Capture().Target.Live(RequireSim()) is { } s && RequireSim().Mode.AreEnemies(s.Metadata.PlayerIndex, RequireRun().Game.HumanPlayersIndexes[0]) ? 1 : 0;
        // Spec 2292: what a click on the objective line shows (the FocusStep value), and the galaxy map and system map markers.
        Autotest.Fields["mech_capture_focus"] = () => (int)MissionFocus.Step(RequireRun().Game, Capture().Where(RequireRun().Game));
        Autotest.Fields["mech_capture_galaxy"] = () => Capture().GetFirstMapNode(RequireRun().Game) is { } n && Capture().IsMapNodeAssociated(n) ? 1 : 0;
        Autotest.Fields["mech_capture_area"] = () => Capture().GetAreaLocation(RequireRun().Game) is null ? 0 : 1;
        Autotest.Fields["mech_capture_here"] = () => RequireRun().Game.CurrentMapNode.UniqueID == Capture().Target.NodeId ? 1 : 0;

        // Survey (spec 136).
        Autotest.Commands["mech_survey_next"] = _ => MissionArea.TeleportPlayers(Survey().Markers.First(m => m.Seconds < TunablesFor(RequireRun().Game).SurveyScanSeconds).Location);
        Autotest.Fields["mech_survey_done"] = () => Survey().Done(RequireRun().Game);
        Autotest.Fields["mech_survey_markers"] = () => Survey().Markers.Count;
        Autotest.Fields["mech_survey_progress"] = () => Survey().Markers.Sum(m => m.Seconds);
        Autotest.Fields["mech_survey_focus"] = () => (int)MissionFocus.Step(RequireRun().Game, Survey().Where(RequireRun().Game));
        Autotest.Fields["mech_sensor"] = () => SimQueries.FirstHumanShip(RequireSim()) is { } s && s.Parts.Any(p => p.Components.Any(c => c is Cosmoteer.Ships.Parts.Sensors.Sensor)) ? 1 : 0;

        // Sun mining (spec 138): helion ore deposits on live asteroids, and their distance to the nearest sun.
        Autotest.Commands["mech_sun_goto"] = _ => MissionArea.TeleportPlayers(SunOreShips().FirstOrDefault()?.DetWorldCenter ?? SunOreStasis().First());
        Autotest.Commands["mech_deliver_goto"] = _ => MissionArea.TeleportPlayers(Deliver().Contact.DetLocation() ?? throw new InvalidOperationException("delivery station is not in this system"));
        Autotest.Fields["mech_sun_ore_asteroids"] = () => SunOreShips().Count() + SunOreStasis().Count();
        Autotest.Fields["mech_sun_ore_units"] = () => SunOreShips().Sum(s => s.Parts.Where(p => p.Rules.Resources.Any(r => r.Type == OreId)).Sum(p => p.Rules.Resources.First(r => r.Type == OreId).Quantity));
        Autotest.Fields["mech_sun_ore_maxdist"] = () => SunOreShips().Select(s => s.DetWorldCenter).Concat(SunOreStasis()).Max(SunDistance);
        Autotest.Fields["mech_sun_ore_mindist"] = () => SunOreShips().Select(s => s.DetWorldCenter).Concat(SunOreStasis()).Min(SunDistance);
        Autotest.Fields["mech_deliver_min"] = () => Deliver().MinAmount;
        Autotest.Fields["mech_deliver_max"] = () => Deliver().MaxAmount;
    }

    /// <summary>
    /// Mechanics tunables for code that runs in a game. Without an active run (the first system of a new career generates before
    /// the run starts) it uses the defaults: in co-op each machine can have a different tunables file, and a file value here would desync
    /// system generation. Limit: a tuned spawn chance does not apply to the first system. Revisit if Core shares the host's tunables before the run starts.
    /// </summary>
    internal static MechanicsTunables TunablesFor(GameRoot? game) =>
        Run.Current is { } run && run.Game == game ? run.T.Mechanics : Defaults;

    static readonly MechanicsTunables Defaults = new();

    /// <summary>
    /// Spec 131: sets the spawn chance of each mechanics group from the tunables before a system generates.
    /// The groups are rules objects shared by all systems of a sector type, so the value applies to every new system.
    /// </summary>
    [HarmonyPatch(typeof(CareerSimModeManager), nameof(CareerSimModeManager.InitSimRoot))]
    static class ChancePatch
    {
        static void Prefix(CareerSimModeManager __instance) => Errors.Guard("mechanics spawn chances", () =>
        {
            if (!Activation.IsModEnabled()) return;
            var t = TunablesFor(__instance.Sim.Game);
            var groups = MissionArea.AllSpawners(__instance.SectorType.SystemGenerator.Spawners).OfType<SimObjectSpawner>().ToList();
            foreach (var kind in Kinds)
            {
                var tag = new ID<SimObjectSpawner>(kind.GroupTag);
                var group = groups.FirstOrDefault(g => g.Tags?.Contains(tag) == true)
                    ?? throw new InvalidOperationException($"spawner group {kind.GroupTag} is missing in sector {__instance.SectorType.ID}");
                group.SpawnChance = kind.Chance(t);
            }
        });
    }

    static List<Vector2> Tagged(SpawnedObjectCollection objects, string tag) =>
        objects.TryGetValue(new ID<SimObjectSpawner>(tag), out var list) ? [.. list.Select(so => so.Location.Center)] : [];

    /// <summary>
    /// Counts the mechanics mission objects (objects with an hc_ tag of a mechanics group) that lie farther from the system center
    /// than the farthest FTL gate. With log, it also writes one line per kind: offers, and each object's distance from the center and the nearest gate.
    /// </summary>
    static int Census(bool log)
    {
        var sim = RequireSim();
        var objects = MissionArea.ExistingSpawnTags(sim);
        var gates = Tagged(objects, "ftl_gate");
        if (gates.Count == 0) throw new InvalidOperationException("no FTL gate in this system");
        float gateRing = gates.Max(g => g.Length);
        int beyond = 0;
        foreach (var kind in Kinds)
        {
            var group = MissionArea.FindGroup(sim, kind.GroupTag);
            var tags = MissionArea.AllSpawners([group]).OfType<SimObjectSpawner>().SelectMany(sp => sp.Tags ?? [])
                .Select(t => t.ToString()).Where(t => t.StartsWith("hc_", StringComparison.Ordinal) && t != kind.GroupTag).Distinct().Order(StringComparer.Ordinal);
            var parts = new List<string>();
            foreach (string tag in tags)
            {
                var at = Tagged(objects, tag);
                beyond += at.Count(p => p.Length > gateRing);
                if (at.Count > 0) parts.Add($"{tag}=[{string.Join(" ", at.Select(p => $"{p.Length:0}/{gates.Min(g => g.DistanceTo(p)):0}"))}]");
            }
            if (log)
            {
                var id = new ID<MissionMetatype>(kind.Metatype);
                Log.Info($"AUTOTEST CENSUS {RequireRun().Mode.CurrentSectorType.ID} {kind.Name}: offers={MissionArea.Offers(sim).Count(m => m.MetatypeID.Equals(id))} "
                    + $"objects (center/gate): {string.Join(" ", parts)}");
            }
        }
        if (log) Log.Info($"AUTOTEST CENSUS gates at {string.Join(" ", gates.Select(g => $"{g.Length:0}"))}; asteroid fields={Tagged(objects, "asteroid_field_poi").Count}; military stations={Tagged(objects, "military_station").Count}; mission objects past the farthest gate={beyond}");
        return beyond;
    }

    static Kind Find(string name) => Kinds.FirstOrDefault(k => k.Name == name) ?? throw new InvalidOperationException($"unknown mechanics mission '{name}'");

    static Run RequireRun() => Autotest.RequireRun();
    static SimRoot RequireSim() => RequireRun().Game.Sim ?? throw new InvalidOperationException("no sim");

    /// <summary>Missions that mech_accept accepted, in order. Test state only.</summary>
    static readonly List<(Kind Kind, Mission Mission)> _accepted = [];

    /// <summary>The leave lines (spec 141) that the mission's objectives show now.</summary>
    static List<Objective.DisplayLine> LeaveLines(Mission m)
    {
        var game = RequireRun().Game;
        var found = new List<Objective>();
        m.GetObjectives(found);
        return found.OfType<ILeaveEarly>().Select(o => LeaveEarly.Line(o, game)).OfType<Objective.DisplayLine>().ToList();
    }

    static Objective.DisplayLine LeaveLine(Kind kind) => LeaveLines(Accepted(kind)) is [var line] ? line
        : throw new InvalidOperationException($"the {kind.Name} mission shows no single leave line now");

    static Mission Accepted(Kind kind) =>
        _accepted.LastOrDefault(a => a.Kind == kind).Mission ?? throw new InvalidOperationException($"no {kind.Name} mission accepted in this test");

    /// <summary>The objective that holds the mission's real work (not the Sequential, TimeLimit or ReceiveRewards around it).</summary>
    static Objective Goal(Mission m)
    {
        var all = new List<Objective>();
        foreach (var o in m.Objectives) o.GetObjectives(all);
        return all.FirstOrDefault(o => o is HoldOutObjective or PrototypeObjective or TowObjective or CaptureObjective or SurveyObjective or Events.HandOverObjective { Goods: true } or MiningEscortObjective or ClaimJumpersObjective)
            ?? throw new InvalidOperationException($"{m.MetatypeID} has no mechanics objective");
    }

    /// <summary>
    /// The objective of the type in the latest mission in the log that has one (this also works after a load), else in the last mission
    /// that mech_accept accepted (the game drops failed missions from the log).
    /// </summary>
    static T Require<T>() where T : Objective
    {
        if (MissionArea.FindObjective<T>() is { } inLog) return inLog;
        for (int i = _accepted.Count - 1; i >= 0; i--)
        {
            var found = new List<T>();
            foreach (var o in _accepted[i].Mission.Objectives) o.GetObjectives(found);
            if (found.Count > 0) return found[0];
        }
        throw new InvalidOperationException($"no accepted mission has a {typeof(T).Name}");
    }

    static HoldOutObjective Hold() => Require<HoldOutObjective>();
    static PrototypeObjective Proto() => Require<PrototypeObjective>();
    static TowObjective Tow() => Require<TowObjective>();
    static MiningEscortObjective Miner() => Require<MiningEscortObjective>();
    static ClaimJumpersObjective Claim() => Require<ClaimJumpersObjective>();
    static Ship ClaimBarge() => Claim().Barge.TargetShip ?? throw new InvalidOperationException("barge is not live");

    /// <summary>The Mining Escort objective spawner of the rules (the group hc_mech_miningescort of this system's sector).</summary>
    static MiningEscortObjective.Spawner MiningSpawner(SimRoot sim)
    {
        var group = MissionArea.FindGroup(sim, Find("miningescort").GroupTag);
        IEnumerable<ObjectiveSpawner> Flat(IEnumerable<ObjectiveSpawner> all) =>
            all.SelectMany(o => o is SequentialObjective.Spawner seq ? Flat(seq.SubObjectives).Prepend(o) : [o]);
        return MissionArea.AllSpawners([group]).OfType<MissionSpawner>().SelectMany(m => Flat(m.Objectives)).OfType<MiningEscortObjective.Spawner>().Single();
    }

    /// <summary>One log line with a miner's order, rock, salvage jobs, mining weapons (target, toggles), pickup jobs, crew jobs and loose ore near.</summary>
    static void MinerDiag(string tag, string label, Ship ship, Func<Ship, Autonomy.AsteroidRef?> rockOf, string ore)
    {
        var sim = RequireSim();
        string cmd = ship.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.MoveCommand { Location: { } to } ? $"move {to.DistanceTo(ship.DetWorldCenter):0} away" : ship.Commands.CurConfirmedCommand?.GetType().Name ?? "none";
        string rock = rockOf(ship) is { } a ? $"{a.Id} live={a.Live is not null} edge={Math.Max(0f, Autonomy.AutonomyWorld.EdgeDistance(ship, a.Center) - a.Radius):0}" : "none";
        string weapons = string.Join("; ", ship.Weapons.Where(w => w.Part.Rules.ID.ToString().Contains("mining")).Select(w =>
            $"{w.Part.Rules.ID.ToString().Replace("cosmoteer.", "")} target={(w is Cosmoteer.Ships.Parts.Weapons.TurretWeapon { Target: { } t } ? t.GetType().Name : "none")} " +
            $"on={string.Join(",", w.Part.Components.OfType<Cosmoteer.Ships.Parts.Logic.IPartComponentToggle>().Where(c => ((Cosmoteer.Ships.Parts.PartComponent)c).Rules.ID.ToString() is "IsOperational" or "PowerToggle" or "AutoTargetToggle").Select(c => (c.IsToggleOn ? 1 : 0)))}"));
        string jobs = string.Join(",", ship.Crew.Assigned.GroupBy(c => c.Job?.GetType().Name ?? "none").OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
        int loose = 0;
        for (int i = 0; i < sim.Nuggets.Count; i++)
            if (sim.Nuggets[i].DetWorldLocation.DistanceTo(ship.DetWorldCenter) <= 1500f) loose += sim.Nuggets[i].Quantity;
        Log.Info($"AUTOTEST {tag} {label}: ore {ore} cmd={cmd} rock={rock} salvage={ship.Resources.GetSalvageJobs(Cosmoteer.Game.Multiplayer.MPValueType.Confirmed).Count()} " +
                 $"speed={(ship.Physics.Body?.LinearVelocity.Length() ?? 0f):0} pickups={ship.Resources.ManualTransferJobs.Count} loose1500={loose} crew=[{jobs}] weapons=[{weapons}]");
    }

    static int _markedOre;
    static int _maxFoam;
    static CaptureObjective Capture() => Require<CaptureObjective>();
    static SurveyObjective Survey() => Require<SurveyObjective>();
    /// <summary>Spec 2384: the sun mining delivery, a goods hand-over.</summary>
    static Events.HandOverObjective Deliver() => Require<Events.HandOverObjective>() is { Goods: true } h ? h : throw new InvalidOperationException("the latest hand-over is no goods delivery");

    /// <summary>
    /// Runs one mechanics group with SpawnChance 1. Arg: kind name, then "nonebula" to lift the in-nebula rules of the group for this one run
    /// (the start system has no ion storm, and its gas cloud may not reach a free spot).
    /// </summary>
    static void TestGenerate(string arg)
    {
        var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts is ["all", ..])
        {
            foreach (var each in Kinds) TestGenerate(string.Join(' ', [each.Name, .. parts[1..]]));
            return;
        }
        var kind = Find(parts.Length > 0 ? parts[0] : "");
        var sim = RequireSim();
        var lifted = new List<(SimObjectSpawner Spawner, List<(ID<Cosmoteer.Nebulas.NebulaTypeRules>, float)>? Old)>();
        if (parts.Contains("nonebula"))
            foreach (var s in MissionArea.AllSpawners([MissionArea.FindGroup(sim, kind.GroupTag)]).OfType<SimObjectSpawner>().Where(s => s.MaxDistanceFromNebulas is not null))
            {
                lifted.Add((s, s.MaxDistanceFromNebulas));
                s.MaxDistanceFromNebulas = null;
            }
        // Real placement: the groups with a Distance of their own are placed from the system center, as in system generation.
        try { MissionArea.GenerateGroups(sim, [kind.GroupTag], Vector2.Zero); }
        finally { foreach (var (s, old) in lifted) s.MaxDistanceFromNebulas = old; }
    }

    /// <summary>Moves the start of the time limit of the latest mission of the kind into the past, so it expires on the next tick.</summary>
    static void TestExpire(string arg)
    {
        var mission = Accepted(Find(arg));
        var limits = new List<TimeLimitObjective>();
        foreach (var o in mission.Objectives) o.GetObjectives(limits);
        var limit = limits.FirstOrDefault() ?? throw new InvalidOperationException($"{arg} has no time limit");
        limit.StartTime = RequireSim().LogicalTime - limit.Duration - 1.0;
        Autotest.Wait(2);
    }

    static void RemoveShip(Ship ship)
    {
        RequireSim().Ships.Remove(ship, dispose: true, handleLostShip: false);
        Autotest.Wait(2);
    }

    /// <summary>Makes a ship a wreck the way the game does when its crew or key parts are gone.</summary>
    static void Wreck(Ship ship) => RequireSim().Mode.SetReducedShipAllegiance(ship, -3, -1);

    static Part? TryCore()
    {
        var o = Proto();
        return o.Holder.Live(RequireSim()) is { } holder && o.CoreCell is { } cell && holder.Parts[cell] is { } p && p.Rules.ID == PrototypeObjective.CoreId ? p : null;
    }

    static Part Core(out Ship holder)
    {
        holder = Proto().Holder.Live(RequireSim()) ?? throw new InvalidOperationException("carrier is not live; run mech_proto_goto and wait");
        return TryCore() ?? throw new InvalidOperationException("the core is not on the carrier");
    }

    /// <summary>
    /// Puts the live hulk next to the station, then the players there. The station may be in stasis, so the spot uses only its center:
    /// 700 past the hulk's own radius is inside DeliveryRadius for any station radius.
    /// </summary>
    static void TestTowDeliver()
    {
        var o = Tow();
        Ship hulk = o.Hulk.Live(RequireSim()) ?? throw new InvalidOperationException("hulk is not live; run mech_tow_goto and wait");
        Vector2 station = o.Station.DetLocation() ?? throw new InvalidOperationException("station is not in this system");
        Vector2 at = station + new Vector2(hulk.DetWorldBoundingCircle.Radius + 700f, 0f);
        Autotest.Teleport(hulk, at);
        MissionArea.TeleportPlayers(at + new Vector2(0f, 800f));
    }

    /// <summary>
    /// The capture path through crew: the target becomes a wreck, the game culls its crew (issue 350), then the first player's crew
    /// claim it.
    /// </summary>
    static void TestClaim()
    {
        var sim = RequireSim();
        Ship ship = Capture().Target.Live(sim) ?? throw new InvalidOperationException("capture target is not live");
        Wreck(ship);
        SimQueries.CullHomeless(ship);
        ship.Metadata.PlayerIndex = RequireRun().Game.HumanPlayersIndexes[0];
        Autotest.Wait(2);
    }

    static IEnumerable<Ship> SunOreShips()
    {
        var sim = RequireSim();
        for (int i = 0; i < sim.Ships.Count; i++)
            if (sim.Ships[i].HasTag(SunOreTag)) yield return sim.Ships[i];
    }

    static IEnumerable<Vector2> SunOreStasis() =>
        RequireSim().Stasis.Where(s => s is Cosmoteer.Simulation.Stasis.StasisDoodadSpawner d && d.Tags?.Contains(SunOreTag) == true).Select(s => s.Location);

    static float SunDistance(Vector2 at) =>
        RequireSim().Doodads.Where(d => d.Tags?.Contains(SunTag) == true).Select(d => d.Location.DistanceTo(at)).DefaultIfEmpty(float.NaN).Min();
}
