using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Commands;
using Cosmoteer.Ships.Special;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Stasis;
using Halfling.Geometry;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Content.Escorts;

namespace HotCargo.Missions;

/// <summary>
/// Entry point of the Missions area (spec section 11). Mission content is rules (mod/missions); the C# part is
/// the custom reward types and autotest commands.
/// </summary>
public static partial class MissionArea
{
    static List<Cosmoteer.Game.ObjectID> _markedMarkers = []; // static-state: autotest marker snapshot

    static Mission LatestOfType(string metatype)
    {
        var id = new ID<MissionMetatype>(metatype);
        return RequireRun().Mode.Missions.LastOrDefault(m => m.MetatypeID.Equals(id)) ?? throw new InvalidOperationException($"no {metatype} mission in the log");
    }

    public static void Register()
    {
        TunablesFile.Validators.Add((t, _) => MissionTunables.Validate(t.Missions));
        MissionMarkers.Register();
        RegisterPaceAutotest();
        // Spec 2600: content can name the Ore Tender and the Blind Courier; both fly for a faction, so one copy per faction.
        ShipDesigns.Add(() =>
        [
            new("Ore Tender", "hc_ore_tender", "hc_ore_tender", Mechanics.MinerShip.Layout, PerFaction: true, Mechanics.MinerShip.Decorate),
            new("Courier", "hc_courier", "hc_courier", CourierShip.Layout, PerFaction: true),
        ]);
        Mayday.Register();
        AggroAutotest.Register();
        MissionPayCheck.Register();
        Ui.CommsHail.Providers.Add(EscortHail.Instance);
        SharedChoice.SharedChoices.Register(EscortHail.Instance);
        // Spec 2250. hc_markers_mark <metatype ID>: remembers the markers of the latest mission of that type in the log; the field
        // hc_markers_left counts how many of them are in the current system. hc_abandon <metatype ID>: abandons that mission (MP input).
        Autotest.Commands["hc_markers_mark"] = arg =>
        {
            _markedMarkers = [.. MissionMarkers.Of(LatestOfType(arg.Trim()))];
            if (_markedMarkers.Count == 0) throw new InvalidOperationException($"the latest {arg.Trim()} mission owns no marker");
        };
        Autotest.Fields["hc_markers_left"] = () => _markedMarkers.Count(id => RequireSim().Doodads[id] is not null);
        // Spec 996: hc_markers_sweep <complete|fail>: every offer in this system that owns a live target area marker (vanilla, Hot Cargo and
        // chain missions: the offers decide, not a list) goes to the log, and each of its objectives that owns a marker completes or fails.
        // The fields then count the markers and those still in the sim. Test only.
        Autotest.Commands["hc_markers_sweep"] = arg => TestMarkerSweep(arg.Trim());
        Autotest.Fields["hc_markers_swept"] = () => _swept.Count;
        Autotest.Fields["hc_markers_swept_left"] = () => _swept.Count(id => RequireSim().Doodads[id] is not null);
        Autotest.Fields["hc_markers_sweep_errors"] = () => _sweepErrors;
        // Spec 1972, 2293: hc_accept_all accepts every offer in this system that has a Hot Cargo objective (the offers decide, not a list).
        // hc_on_map_missing counts the missions in progress with an active Hot Cargo objective here that show nothing on the map.
        Autotest.Commands["hc_accept_all"] = _ => TestAcceptAll();
        Autotest.Fields["hc_on_map_checked"] = () => OnMap().Checked;
        Autotest.Fields["hc_on_map_missing"] = () => OnMap().Missing;
        // Spec 996: hc_marker_orphan spawns a target area marker with a mission marker tag of the rules and no mission, as a mission
        // spawner that dropped its offer leaves it. hc_marker_orphans counts such markers that no mission in progress or offer names.
        Autotest.Commands["hc_marker_orphan"] = _ =>
        {
            var sim = RequireSim();
            var tag = MissionMarkers.MissionTags(sim).Order().First();
            var rules = (Cosmoteer.Simulation.Doodads.POIDoodadRules)Cosmoteer.GameApp.Rules.GetDoodadRules(MissionMarkers.TargetArea);
            var at = sim.Ships.HumanPlayerSignificantShips.First().DetWorldCenter + new Vector2(3000f, 0f);
            var poi = rules.SpawnAt(sim, at, Halfling.Geometry.Direction.Zero, sim.Rand, null, null, null, loadInstantly: true, default, 1000f, [tag]);
            Log.Info($"AUTOTEST orphan marker {poi?.UniqueID} with tag {tag}");
        };
        Autotest.Fields["hc_marker_orphans"] = () =>
        {
            var sim = RequireSim();
            var run = RequireRun();
            var owned = run.Mode.Missions.SelectMany(MissionMarkers.LiveOf).Concat(Contracts.ContractBook.Offers(sim).SelectMany(o => MissionMarkers.Of(o.Mission))).ToHashSet();
            var tags = MissionMarkers.MissionTags(sim);
            return sim.Doodads.OfType<Cosmoteer.Simulation.Doodads.POIDoodad>()
                .Count(p => p.Rules.ID == MissionMarkers.TargetArea && p.Tags is { } t && t.Overlaps(tags) && !owned.Contains(p.UniqueID));
        };
        // Spec 2251: a vanilla Visit mission through the real inputs. hc_visit_accept: the galaxy offer for the neighbor that "jump" takes.
        // hc_visit_collect: the receive payment button of the nearest station. Field hc_visit: 0 none, 1 on the way, 2 arrived and the
        // reward waits at the stations of the system, 3 paid and out of the log, 4 other.
        Autotest.Commands["hc_visit_accept"] = _ => VisitAccept();
        Autotest.Commands["hc_visit_collect"] = _ => VisitCollect();
        Autotest.Fields["hc_visit"] = () => VisitState();
        // Test slots start with empty settings, so tutorial codex pages are unseen. The combat tutorial pauses the game
        // the first time an enemy is in sight without a station in sight, which freezes the escort. Tests turn that off.
        // Remembers money, for hc_money_gain.
        Autotest.Commands["hc_mark"] = _ => _markedMoney = RequireRun().Game.LocalPlayerState.Money;

        Autotest.Fields["hc_money_gain"] = () => RequireRun().Game.LocalPlayerState.Money - _markedMoney;
        Autotest.Fields["hc_escort_raiders"] = () => TaggedShips(RequireSim(), EscortRaiders.TagName).Count;
        // Live raiders whose attack command targets the escort.
        Autotest.Fields["hc_raiders_on_escort"] = () =>
        {
            Ship? escort = RequireGuarded().Escort?.TargetShip;
            return escort is null ? 0 : TaggedShips(RequireSim(), EscortRaiders.TagName).Count(t => t.Live?.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.AttackCommand a && a.Target == escort);
        };
        // Spec 1881 to 1884, for every escort that meets the players (Convoy Duty, the chain escorts, the Mining Escort): the newest one.
        Autotest.Fields["hc_guard_alone"] = () => RequireGuarded().Guard.Guarded ? 0 : 1;
        Autotest.Fields["hc_guard_exposed"] = () => (float)RequireGuarded().Guard.ExposedSeconds;
        Autotest.Fields["hc_guard_live"] = () => RequireGuarded().Escort.TargetShip is null ? 0 : 1;
        Autotest.Fields["hc_guard_failed"] = () => ((Cosmoteer.Modes.Career.Missions.Objectives.Objective)RequireGuarded()).Completion == CompletionState.Failed ? 1 : 0;
        // Live raid ships of the newest escort, and how many of them attack it.
        // Raid ships live or in stasis: a raider on the far side of the escort from the players is out of the live range at once, so a
        // count of live ships differed between the host (at the spawn tick) and the client (some ticks later).
        Autotest.Fields["hc_guard_raiders"] = () =>
        {
            int raiders = RequireGuarded().Guard.RaidAllegiance;
            return raiders == 0 ? 0 : GuardRaiders().Count + RequireSim().Stasis.Count(s => s.ObjectAllegiance == raiders);
        };
        Autotest.Fields["hc_guard_raiders_on_escort"] = () =>
            RequireGuarded().Escort.TargetShip is { } escort ? GuardRaiders().Count(r => r.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.AttackCommand a && a.Target == escort) : 0;
        // Spec 1886: the warning ring, the seconds that the alone line shows, and the escort's time alone before raiders take it.
        Autotest.Fields["hc_guard_ring"] = () => RequireGuarded().Guard.MarkerId is { } id && RequireSim().Doodads[id] is not null ? 1 : 0;
        Autotest.Fields["hc_guard_left"] = () => EscortGuard.ShownSeconds(RequireGuarded().Guard, RequireRun().Game);
        Autotest.Fields["hc_guard_lost_after"] = () => RequireGuarded().Guard.LostAfter(MissionArea.TunablesFor(RequireRun().Game));
        // hc_guard_mark: remembers the newest escort's ship. Field hc_guard_marked_taken: 1 when that ship (live or in stasis) is hostile to the players.
        Autotest.Commands["hc_guard_mark"] = _ =>
        {
            _markedGuardShip = RequireGuarded().Escort.ShipID;
            _markedGuardRing = RequireGuarded().Guard.MarkerId;
        };
        // hc_guard_marked_ring: 1 while the alone ring that hc_guard_mark saw is still in the sim (C4: it goes with its step).
        Autotest.Fields["hc_guard_marked_ring"] = () => _markedGuardRing is { } ring && RequireSim().Doodads[ring] is not null ? 1 : 0;
        Autotest.Fields["hc_guard_marked_taken"] = () =>
        {
            var sim = RequireSim();
            int owner = sim.Ships[_markedGuardShip]?.Metadata.PlayerIndex
                ?? (sim.Stasis.FirstOrDefault(s => s.ReservedObjectID == _markedGuardShip) as Cosmoteer.Simulation.Stasis.StasisShipSpawner)?.ObjectAllegiance
                ?? throw new InvalidOperationException("the marked escort is gone");
            return sim.RequireGame().HumanPlayersIndexes.Any(h => sim.Mode.AreEnemies(owner, h)) ? 1 : 0;
        };
        // hc_guard_expose <seconds>: sets the time alone, so a test does not wait for the raid or the loss.
        Autotest.Commands["hc_guard_expose"] = arg => RequireGuarded().Guard.ExposedSeconds = double.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
        // hc_guard_goto [distance]: the players next to the newest escort, or this much farther away (any escort, the miner too).
        Autotest.Commands["hc_guard_goto"] = arg => TeleportPlayers((RequireGuarded().Escort.DetLocation() ?? throw new InvalidOperationException("escort is not in this system"))
            + new Vector2(arg.Trim().Length == 0 ? 0f : float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture), 0f));
        // hc_guard_diag: one log line for each raid ship of the newest escort (place, order, whether it is an enemy of the escort).
        Autotest.Commands["hc_guard_diag"] = _ =>
        {
            var sim = RequireSim();
            Ship? escort = RequireGuarded().Escort.TargetShip;
            foreach (Ship r in GuardRaiders())
                Log.Info($"AUTOTEST GUARD raider {r.Metadata.PlainShipName} p{r.Metadata.PlayerIndex} at {r.DetWorldCenter} dist={(escort is null ? -1 : r.DetWorldCenter.DistanceTo(escort.DetWorldCenter)):0} " +
                         $"cmd={r.Commands.CurConfirmedCommand?.GetType().Name} target={(r.Commands.CurConfirmedCommand as Cosmoteer.Ships.Commands.AttackCommand)?.Target?.Metadata.PlainShipName} " +
                         $"enemy={(escort is null ? "?" : sim.Mode.AreEnemies(r.Metadata.PlayerIndex, escort.Metadata.PlayerIndex).ToString())} origin={r.AI?.PreferredOrigin} modules={string.Join(",", r.AI?.StrategyModules.Select(m => m.GetType().Name) ?? [])}");
        };
        // hc_guard_camera <size>: centers the camera on the newest escort, this many units wide (screenshots).
        Autotest.Commands["hc_guard_camera"] = arg =>
        {
            Vector2 at = RequireGuarded().Escort.DetLocation() ?? throw new InvalidOperationException("escort is not in this system");
            Autotest.Commands["camera"](string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{at.X} {at.Y} {arg.Trim()}"));
        };
        // hc_guard_clear_raiders: removes the live raid ships of the newest escort (sim; "mp" in co-op), so a later step is not a fight.
        // Spec 2430 to 2434, the Mayday. hc_mayday_start: starts one now (no chance roll, no pacer).
        Autotest.Commands["hc_mayday_start"] = _ => _mayday = Mayday.Start(RequireRun(), RequireSim()) ?? throw new InvalidOperationException("no mayday started");
        // hc_mayday_roll <chance>: the arrival roll (spec 2430) with this chance; at 1 a mayday is due MaydayDelaySeconds later.
        Autotest.Commands["hc_mayday_roll"] = arg => Mayday.Roll(RequireRun(), RequireSim(), float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture));
        Autotest.Fields["hc_mayday_due"] = () => RequireRun().State.Mayday.Node is null ? 0 : 1;
        Autotest.Fields["hc_mayday_active"] = () => RequireRun().Mode.Missions.Count(m => m.MetatypeID.Equals(Mayday.Metatype) && m.Completion == CompletionState.InProgress);
        Autotest.Fields["hc_mayday_attackers"] = () => RequireMayday().AttackersLeft(RequireSim());
        Autotest.Fields["hc_mayday_hull"] = () => RequireMayday().HullPercent() ?? -1;
        Autotest.Fields["hc_mayday_done"] = () => RequireMayday().Completion == CompletionState.Completed ? 1 : 0;
        Autotest.Fields["hc_mayday_failed"] = () => RequireMayday().Completion == CompletionState.Failed ? 1 : 0;
        Autotest.Fields["hc_mayday_ring"] = () => RequireMayday().RingId is { } id && RequireSim().Doodads[id] is not null ? 1 : 0;
        // Live attackers whose attack order targets the victim.
        Autotest.Fields["hc_mayday_on_victim"] = () =>
        {
            var o = RequireMayday();
            Ship? victim = o.Victim.TargetShip;
            var sim = RequireSim();
            int n = 0;
            for (int i = 0; i < sim.Ships.Count; i++)
                if (sim.Ships[i].Metadata.PlayerIndex == o.Attackers && sim.Ships[i].Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.AttackCommand a && a.Target == victim && victim is not null) n++;
            return n;
        };
        // Distance from the victim to the nearest player ship: it runs to the players.
        Autotest.Fields["hc_mayday_victim_dist"] = () =>
        {
            Ship v = RequireMayday().Victim.TargetShip ?? throw new InvalidOperationException("victim is not live");
            return RequireSim().Ships.HumanPlayerSignificantShips.Min(h => h.DetWorldCenter.DistanceTo(v.DetWorldCenter));
        };
        // hc_mayday_camera <size>: the camera on the victim, this many units wide (screenshots).
        Autotest.Commands["hc_mayday_camera"] = arg =>
        {
            Vector2 at = RequireMayday().Victim.DetLocation() ?? throw new InvalidOperationException("the victim is not in this system");
            Autotest.Commands["camera"](string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{at.X} {at.Y} {arg.Trim()}"));
        };
        Autotest.Commands["hc_mayday_kill_attackers"] = _ =>
        {
            var o = RequireMayday();
            var sim = RequireSim();
            foreach (Ship s in Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i]).Where(s => s.Metadata.PlayerIndex == o.Attackers).ToList())
                sim.Ships.Remove(s, dispose: true, handleLostShip: false);
            // An attacker that spawned past the live range waits in stasis.
            foreach (var s in sim.Stasis.OfType<StasisShipSpawner>().Where(s => s.ObjectAllegiance == o.Attackers).ToList()) sim.Stasis.RemoveStasisSpawner(s);
        };
        Autotest.Commands["hc_mayday_kill_victim"] = _ =>
        {
            Ship v = RequireMayday().Victim.TargetShip ?? throw new InvalidOperationException("victim is not live");
            RequireSim().Ships.Remove(v, dispose: true, handleLostShip: false);
        };
        // hc_mayday_collect: the players at the station that pays (the mission's ReceiveRewards contact), then its receive payment button.
        // #313: the paying station gives missions (it has a mission module), so the pay step can register there.
        Autotest.Fields["hc_mayday_payer_missions"] = () => MaydayPayer().GetProvidedMissions() is null ? 0 : 1;
        // hc_military_goto: the players next to the nearest military station, live or in stasis, so a mayday that starts now finds it
        // nearest. Test only.
        Autotest.Commands["hc_military_goto"] = _ =>
        {
            var sim = RequireSim();
            Vector2 from = sim.Ships.HumanPlayerSignificantShips.First().DetWorldCenter;
            var military = TaggedShips(sim, "military_station").MinBy(t => t.Location.DistanceTo(from));
            if (military == default) throw new InvalidOperationException("no military station in this system");
            Log.Info($"AUTOTEST military station {military.Id} at {military.Location}");
            var at = Autotest.ClearSpotNear(sim, military.Location, 900f, sim.Ships.HumanPlayerSignificantShips.Max(s => s.WorldBoundingRadius));
            foreach (Ship s in sim.Ships.HumanPlayerSignificantShips.ToList()) Autotest.Teleport(s, at);
            Autotest.Wait(3);
        };
        Autotest.Commands["hc_mayday_collect"] = _ =>
        {
            var m = _mayday ?? throw new InvalidOperationException("no mayday; run hc_mayday_start first");
            var sim = RequireSim();
            var station = MaydayPayer();
            var me = sim.Ships.HumanPlayerSignificantShips.First();
            var at = Autotest.ClearSpotNear(sim, station.DetWorldCenter, 900f, me.WorldBoundingRadius);
            foreach (Ship s in sim.Ships.HumanPlayerSignificantShips.ToList()) Autotest.Teleport(s, at);
            var id = station.StationID;
            Autotest.WaitFor(() => sim.Ships[id] is not null, 20, "the station to leave stasis", then: () =>
                RequireRun().Game.NetManager.EnqueueInput(new Cosmoteer.Modes.Career.Comms.CommMissionsTab.MPMissionPaymentInput(sim.Ships[id]!, m)));
        };
        Autotest.Commands["hc_guard_clear_raiders"] = _ =>
        {
            foreach (Ship r in GuardRaiders()) RequireSim().Ships.Remove(r, dispose: true, handleLostShip: false);
        };
        // Relations (spec 36, 37): counts of tagged ships that are enemies of a human player, or of the given target tag.
        Autotest.Fields["hc_allies"] = () => TaggedShips(RequireSim(), "hc_assault_ally").Count;
        Autotest.Fields["hc_allies_vs_player"] = () => EnemiesOfPlayer("hc_assault_ally");
        Autotest.Fields["hc_allies_vs_target"] = () => EnemiesOf("hc_assault_ally", "hc_assault_station");
        Autotest.Fields["hc_escort_vs_player"] = () => EnemiesOfPlayer("hc_escort_ship");
        Autotest.Fields["hc_raiders_vs_escort"] = () => EnemiesOf(EscortRaiders.TagName, "hc_escort_ship");
        Autotest.Fields["hc_raiders_vs_player"] = () => EnemiesOfPlayer(EscortRaiders.TagName);
    }

    /// <summary>
    /// Mission tunables for code that runs in a game. The first system of a new career generates before the run starts,
    /// so it reads the tunables file like Run.Start does. Multiplayer uses the defaults there, like Run.Start.
    /// </summary>
    internal static MissionTunables TunablesFor(GameRoot game) =>
        Run.Current is { } run && run.Game == game ? run.T.Missions
        : TunablesFile.ForNewGame(game).Missions;

    static int _markedMoney; // static-state: autotest money baseline
    static Cosmoteer.Game.ObjectID _markedGuardShip; // static-state: autotest guard ship handle
    static Cosmoteer.Game.ObjectID? _markedGuardRing; // static-state: autotest guard ring handle

    static Run RequireRun() => Autotest.RequireRun();
    static SimRoot RequireSim() => RequireRun().Game.Sim ?? throw new InvalidOperationException("no sim");

    /// <summary>All offered missions in the current system: every station list, the system list and the galaxy list.</summary>
    internal static IEnumerable<Mission> Offers(SimRoot sim)
    {
        foreach (MetaSpaceStation station in SpaceStation.GetStations(sim, onlyOperating: false))
            foreach (Mission m in station.GetProvidedMissions() ?? new MissionList())
                yield return m;
        foreach (Mission m in ((CareerSimModeManager)sim.Mode).SimGlobalAvailableMissions) yield return m;
        foreach (Mission m in ((CareerGameModeManager)sim.RequireGame().Mode).GameGlobalAvailableMissions) yield return m;
    }

    /// <summary>Runs the Hot Cargo spawner groups now. Arg: escort, assault or all.</summary>
    static readonly HashSet<Cosmoteer.Game.ObjectID> _swept = []; // static-state: autotest mission sweep diagnostic set
    static int _sweepErrors; // static-state: autotest mission sweep error count

    static void TestAcceptAll()
    {
        var run = RequireRun();
        var sim = RequireSim();
        var accepted = new List<string>();
        foreach (var copies in Contracts.ContractBook.Offers(sim).GroupBy(o => o.Mission.MissionID).OrderBy(g => g.Key).ToList())
        {
            var m = copies.First().Mission;
            var objectives = new List<Cosmoteer.Modes.Career.Missions.Objectives.Objective>();
            m.GetObjectives(objectives);
            if (!objectives.Any(o => o.GetType().Assembly == typeof(MissionArea).Assembly)) continue;
            foreach (var (_, list) in copies) list.RemoveMission(m);
            run.Mode.Missions.AddMission(m, track: false);
            accepted.Add(m.MetatypeID.ToString());
        }
        // Coverage: Hot Cargo mission types (metatype IDs from the rules) that had no offer here.
        var ours = Cosmoteer.GameApp.Rules.CareerMode.MissionMetatypes.Keys.Select(k => k.ToString()).Where(k => k.StartsWith("HotCargo", StringComparison.Ordinal));
        Log.Info($"AUTOTEST ACCEPT ALL: {accepted.Count} offers [{string.Join(" ", accepted.Order())}]; no offer here: [{string.Join(" ", ours.Except(accepted).Order())}]");
        Autotest.Wait(3);
    }

    static (int Checked, int Missing) OnMap()
    {
        var run = RequireRun();
        var sim = RequireSim();
        var pois = sim.Doodads.OfType<Cosmoteer.Simulation.Doodads.POIDoodad>().ToList();
        int seen = 0, missing = 0;
        foreach (Mission m in run.Mode.Missions)
        {
            if (m.Completion != CompletionState.InProgress || !MissionMarkers.ActiveHotCargo(run.Game, m, sim.NodeId()).Any()) continue;
            seen++;
            if (MissionMarkers.Shown(sim, m, pois)) continue;
            missing++;
            Log.Info($"AUTOTEST off the map: {m.MetatypeID} {m.MissionID}");
        }
        return (seen, missing);
    }

    static void TestMarkerSweep(string mode)
    {
        bool fail = mode switch { "complete" => false, "fail" => true, _ => throw new InvalidOperationException($"hc_markers_sweep: complete or fail, not '{mode}'") };
        var run = RequireRun();
        var sim = RequireSim();
        _swept.Clear();
        _sweepErrors = 0;
        // One offer can sit in several lists as copies with the same MissionID.
        foreach (var copies in Contracts.ContractBook.Offers(sim).GroupBy(o => o.Mission.MissionID).OrderBy(g => g.Key).ToList())
        {
            var m = copies.First().Mission;
            var ids = MissionMarkers.Of(m).Distinct()
                .Where(id => sim.Doodads[id] is Cosmoteer.Simulation.Doodads.POIDoodad poi && poi.Rules.ID == MissionMarkers.TargetArea).ToList();
            if (ids.Count == 0) continue;
            try
            {
                foreach (var (_, list) in copies) list.RemoveMission(m);
                run.Mode.Missions.AddMission(m, track: false);
                var objectives = new List<Cosmoteer.Modes.Career.Missions.Objectives.Objective>();
                m.GetObjectives(objectives);
                foreach (var o in objectives.Where(o => o.Completion == CompletionState.InProgress && MissionMarkers.OwnedBy(o).Any()))
                    if (fail) o.Fail(); else o.Complete();
                _swept.UnionWith(ids);
                Log.Info($"AUTOTEST MARKERS {mode} {m.MetatypeID} {m.MissionID}: {ids.Count} marker(s) [{string.Join(" ", ids)}]");
            }
            catch (Exception ex)
            {
                _sweepErrors++;
                Log.Error($"AUTOTEST MARKERS {mode} {m.MetatypeID} {m.MissionID}: {ex}");
            }
        }
        Autotest.Wait(2);
    }

    /// <summary>The spawner group with the tag in the sector generator. Throws when the mission rules did not load.</summary>
    internal static SimObjectSpawner FindGroup(SimRoot sim, string groupTag)
    {
        var tag = new ID<SimObjectSpawner>(groupTag);
        return AllSpawners(((CareerSimModeManager)sim.Mode).SectorType.SystemGenerator.Spawners)
            .OfType<SimObjectSpawner>().FirstOrDefault(s => s.Tags?.Contains(tag) == true)
            ?? throw new InvalidOperationException($"spawner group {tag} not found in the sector generator; are the mission rules loaded?");
    }

    /// <summary>
    /// Runs spawner groups now, with SpawnChance forced to 1. The groups' parent location is <paramref name="root"/>, by default the
    /// first player ship. Pass Vector2.Zero to place them like real system generation does (relative to the system center).
    /// Single player test helper; it uses sim.Rand from a GUI frame.
    /// </summary>
    internal static void GenerateGroups(SimRoot sim, IReadOnlyList<string> groupTags, Vector2? root = null)
    {
        var mode = (CareerSimModeManager)sim.Mode;
        var groups = groupTags.Select(t => FindGroup(sim, t)).ToList();
        var objects = ExistingSpawnTags(sim);
        var parentTree = new List<SimSpawner.SpawnedObject> { new(root ?? sim.Ships.HumanPlayerSignificantShips.First().DetWorldCenter) };
        uint batch = 0, fleet = 0;
        var saved = groups.Select(g => (Group: g, Chance: g.SpawnChance)).ToList();
        try
        {
            foreach (var g in groups)
            {
                g.SpawnChance = 1f;
                g.Spawn(sim, sim.Rand, parentTree, 0, ref batch, ref fleet, loadInstantly: true, [], objects, mode.GetSpawnFlags(), 0f);
            }
        }
        finally
        {
            foreach (var (g, chance) in saved) g.SpawnChance = chance;
        }
        Log.Info($"AUTOTEST generated groups: {string.Join(", ", groupTags)}");
        Autotest.Wait(2);
    }

    /// <summary>
    /// Spawn tags of the objects that already exist, with their IDs.
    /// SimulationGenerator's addExistingSpawnTags leaves out the IDs of objects in stasis, and missions that spawn at a station need them.
    /// </summary>
    internal static SpawnedObjectCollection ExistingSpawnTags(SimRoot sim)
    {
        var objects = new SpawnedObjectCollection();
        void Add(HashSet<ID<SimObjectSpawner>>? tags, SimSpawner.SpawnedObject so)
        {
            foreach (var tag in tags ?? [])
            {
                if (!objects.TryGetValue(tag, out var list)) objects.Add(tag, list = []);
                list.Add(so);
            }
        }
        for (int i = 0; i < sim.Ships.Count; i++) Add(sim.Ships[i].Tags, new(sim.Ships[i], null, null));
        foreach (StasisSpawner s in sim.Stasis.OrderBy(s => s.ReservedObjectID))
        {
            var tags = s is StasisDoodadSpawner d ? d.Tags : SimQueries.StasisTags(s);
            Add(tags, new(new Circle(s.Location, 0f), s.ReservedObjectID, s, playerIndex: s.ObjectAllegiance));
        }
        foreach (var d in sim.Doodads) Add(d.Tags, new(new Circle(d.Location, d.Rules.SpawnRadius), d.UniqueID));
        return objects;
    }

    internal static IEnumerable<SimSpawner> AllSpawners(IEnumerable<SimSpawner> roots)
    {
        foreach (SimSpawner s in roots)
        {
            yield return s;
            if (s is SimObjectSpawner { SubSpawners: { } subs })
                foreach (SimSpawner sub in AllSpawners(subs)) yield return sub;
        }
    }

    static Mission? _visit; // static-state: autotest visit mission handle

    static void VisitAccept()
    {
        var run = RequireRun();
        var next = run.Game.CurrentMapNode.Connections.FirstOrDefault(n => !run.State.VisitedNodes.Contains(n.UniqueID))
            ?? throw new InvalidOperationException("no unvisited neighbor system");
        var gotos = new List<Cosmoteer.Modes.Career.Missions.Objectives.GotoNodeObjective>();
        _visit = run.Mode.GameGlobalAvailableMissions.FirstOrDefault(m =>
        {
            gotos.Clear();
            foreach (var o in m.Objectives) o.GetObjectives(gotos);
            return m.MetatypeID.ToString() == "VisitSystem" && gotos.Any(g => g.MapNodeID == next.UniqueID);
        }) ?? throw new InvalidOperationException($"no Visit offer for {next.Name}");
        run.Game.NetManager.EnqueueInput(new Cosmoteer.Modes.Career.Comms.CommMissionsTab.MPAcceptMissionInput(
            Cosmoteer.Modes.Career.Comms.CommMissionsTab.MissionSourceType.GameGlobal, null, _visit));
        Log.Info($"AUTOTEST Visit {next.Name} offered, fame prerequisite {_visit.FamePrereq}");
    }

    static void VisitCollect() => CollectAt(_visit ?? throw new InvalidOperationException("no Visit mission; run hc_visit_accept first"));

    /// <summary>
    /// Moves the players next to the station that pays the mission, then presses its receive payment button. Vanilla ReceiveRewards pays
    /// only at the station that offered the mission (Mission.SpawnedAt); a mission without one (a galaxy offer) pays at the nearest station
    /// that gives missions.
    /// </summary>
    internal static void CollectAt(Mission m)
    {
        var sim = RequireSim();
        var me = sim.Ships.HumanPlayerSignificantShips.First();
        // The offering station can be in stasis (far from the players): it wakes when they arrive.
        var station = m.SpawnedAt is { } at0
            ? SpaceStation.GetStations(sim, onlyOperating: false).Where(st => st.StationID == at0.ShipID).Select(st => (MetaSpaceStation?)st).FirstOrDefault()
              ?? throw new InvalidOperationException($"the station that offered {m.MetatypeID} is not in this system")
            : SpaceStation.GetStations(sim, onlyOperating: true).Where(st => st.GetProvidedMissions() is not null)
                .OrderBy(st => st.DetWorldCenter.DistanceTo(me.DetWorldCenter)).ThenBy(st => st.StationID).Select(st => (MetaSpaceStation?)st).FirstOrDefault();
        if (station is not { } st0) throw new InvalidOperationException("no station that gives missions in this system");
        var id = st0.StationID;
        var at = Autotest.ClearSpotNear(sim, st0.DetWorldCenter, 900f, me.WorldBoundingRadius);
        foreach (Ship s in sim.Ships.HumanPlayerSignificantShips.ToList()) Autotest.Teleport(s, at);
        Autotest.WaitFor(() => sim.Ships[id] is not null, 20, "the station to leave stasis", then: () =>
        {
            RequireRun().Game.NetManager.EnqueueInput(new Cosmoteer.Modes.Career.Comms.CommMissionsTab.MPMissionPaymentInput(sim.Ships[id]!, m));
            Log.Info($"AUTOTEST payment of {m.MetatypeID} at {sim.Ships[id]!.Metadata.PlainShipName}");
        });
    }

    static int VisitState()
    {
        var run = RequireRun();
        if (_visit is not { } m) return 0;
        if (!run.Mode.Missions.ContainsMission(m)) return m.Completion == CompletionState.Completed ? 3 : 4;
        var gotos = new List<Cosmoteer.Modes.Career.Missions.Objectives.GotoNodeObjective>();
        foreach (var o in m.Objectives) o.GetObjectives(gotos);
        if (gotos.All(g => g.Completion == CompletionState.InProgress)) return 1;
        return ((CareerSimModeManager)RequireSim().Mode).SimGlobalPendingRewards.ContainsMission(m) ? 2 : 4;
    }

    /// <summary>Accepts the first offered mission of the metatype, like CommMissionsTab.MPAcceptMissionInput does.</summary>
    internal static Mission AcceptOffer(string metatype)
    {
        var sim = RequireSim();
        var id = new ID<MissionMetatype>(metatype);
        foreach (MetaSpaceStation station in SpaceStation.GetStations(sim, onlyOperating: false))
        {
            if (station.GetProvidedMissions() is not { } list) continue;
            if (list.FirstOrDefault(m => m.MetatypeID.Equals(id)) is not { } mission) continue;
            list.RemoveMission(mission);
            RequireRun().Mode.Missions.AddMission(mission, track: true);
            Log.Info($"AUTOTEST accepted {metatype}");
            return mission;
        }
        throw new InvalidOperationException($"no {metatype} offer in this system");
    }

    /// <summary>The objective of the given type in the latest accepted mission that has one.</summary>
    internal static T? FindObjective<T>() where T : Cosmoteer.Modes.Career.Missions.Objectives.Objective
    {
        var found = new List<T>();
        foreach (Mission m in RequireRun().Mode.Missions)
            foreach (var o in m.Objectives) o.GetObjectives(found);
        return found.LastOrDefault();
    }

    static T RequireObjective<T>() where T : Cosmoteer.Modes.Career.Missions.Objectives.Objective =>
        FindObjective<T>() ?? throw new InvalidOperationException($"no accepted mission has a {typeof(T).Name}");

    static Mission? _mayday; // static-state: autotest mayday mission handle

    /// <summary>The station where the newest mayday pays: the contact of its ReceiveRewards step.</summary>
    static MetaSpaceStation MaydayPayer()
    {
        var m = _mayday ?? throw new InvalidOperationException("no mayday; run hc_mayday_start first");
        var objectives = new List<Cosmoteer.Modes.Career.Missions.Objectives.Objective>();
        m.GetObjectives(objectives);
        var contact = objectives.OfType<Cosmoteer.Modes.Career.Missions.Objectives.ReceiveRewardsObjective>().Single().ContactShip
            ?? throw new InvalidOperationException("the mayday pays at no station");
        return SpaceStation.GetStations(RequireSim(), onlyOperating: false).Single(st => st.StationID == contact.ShipID);
    }
    static MaydayObjective RequireMayday()
    {
        var m = _mayday = _mayday ?? RequireRun().Mode.Missions.LastOrDefault(x => x.MetatypeID.Equals(Mayday.Metatype))
            ?? throw new InvalidOperationException("no mayday in the log");
        var found = new List<MaydayObjective>();
        m.GetObjectives(found);
        return found.Single();
    }

    /// <summary>The newest objective that meets the players and then runs the guard rule.</summary>
    static IMeetingEscort RequireGuarded() => FindGuarded() ?? throw new InvalidOperationException("no accepted mission has an escort");

    /// <summary>The newest escort that meets the players, or null when none runs now (a content escort step that ended).</summary>
    static IMeetingEscort? FindGuarded()
    {
        var found = new List<Cosmoteer.Modes.Career.Missions.Objectives.Objective>();
        foreach (Mission m in RequireRun().Mode.Missions)
            foreach (var o in m.Objectives) o.GetObjectives(found);
        return found.OfType<IMeetingEscort>().LastOrDefault(o => o.Escort is not null);
    }

    static List<Ship> GuardRaiders()
    {
        int raiders = RequireGuarded().Guard.RaidAllegiance;
        return raiders == 0 ? [] : [.. RequireSim().Ships.Where(s => s.Metadata.PlayerIndex == raiders)];
    }

    /// <summary>
    /// Test only. Each player ship next to a point: the first 400 away, each next one 250 farther. With <paramref name="clear"/>, each spot
    /// moves to a clear spot (Autotest.ClearSpotNear) when it lies on a ship, rock or gate, live or in stasis (#308: the blind courier never
    /// reached players that landed there). Off by default: many steps rely on the exact distances.
    /// </summary>
    internal static void TeleportPlayers(Vector2 near, bool clear = false)
    {
        var sim = RequireSim();
        int i = 0;
        foreach (Ship s in sim.Ships.HumanPlayerSignificantShips.ToList())
        {
            var spot = near + new Vector2(400 + 250 * i++, 0);
            Autotest.Teleport(s, clear ? Autotest.ClearSpotNear(sim, spot, 0f, s.WorldBoundingRadius) : spot);
        }
        Autotest.Wait(3);
    }

    static List<SimQueries.TaggedShip> TaggedShips(SimRoot sim, string tagName) => SimQueries.TaggedShips(sim, new ID<SimObjectSpawner>(tagName));

    static int EnemiesOfPlayer(string tag)
    {
        var sim = RequireSim();
        var humans = sim.RequireGame().HumanPlayersIndexes;
        return TaggedShips(sim, tag).Count(t => humans.Any(h => sim.Mode.AreEnemies(t.PlayerIndex, h)));
    }

    static int EnemiesOf(string tag, string targetTag)
    {
        var sim = RequireSim();
        var targets = TaggedShips(sim, targetTag);
        if (targets.Count == 0) throw new InvalidOperationException($"no ships tagged {targetTag}");
        return TaggedShips(sim, tag).Count(t => targets.All(x => sim.Mode.AreEnemies(t.PlayerIndex, x.PlayerIndex)));
    }
}
