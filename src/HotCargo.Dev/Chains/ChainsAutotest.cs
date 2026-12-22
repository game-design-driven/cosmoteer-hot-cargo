using Cosmoteer.Modes.Career.Comms;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Events;

namespace HotCargo.Chains;

/// <summary>Autotest commands and fields for the Chains area (CHAINS.md).</summary>
internal static class ChainsAutotest
{
    static Cosmoteer.Game.ObjectID? _guard;
    static ChainInstance? _test;

    static Run RequireRun() => Autotest.RequireRun();
    static SimRoot RequireSim() => RequireRun().Game.Sim ?? throw new InvalidOperationException("no sim");

    static ChainInstance Test() => _test is { } c && RequireRun().State.Chains.Instances.Contains(c)
        ? c
        : _test = RequireRun().State.Chains.Instances.LastOrDefault() ?? throw new InvalidOperationException("no chain; run chain_force first");

    static Mission? StageMission()
    {
        var c = Test();
        if (c.MissionId is not { } id) return null;
        return RequireRun().Mode.Missions[id] ?? (ChainRunner.FindStation(RequireSim(), c.StationId)?.GetProvidedMissions()?[id]);
    }

    /// <summary>Test only: the live station ship of the test chain.</summary>
    internal static Cosmoteer.Ships.Ship TestStationShip() =>
        (ChainRunner.FindStation(RequireSim(), Test().StationId) ?? throw new InvalidOperationException("the chain station is not in this system")).PhysicalShip
        ?? throw new InvalidOperationException("the chain station is in stasis; run chain_tostation first");

    internal static void Register()
    {
        Autotest.Commands["chain_force"] = arg =>
        {
            var run = RequireRun();
            var sim = RequireSim();
            var s = run.State.Chains;
            s.AssignedNodes.Add(sim.NodeId());
            var at = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships");
            var stations = ChainRunner.Stations(sim).OrderBy(st => st.DetWorldCenter.DistanceSquaredTo(at)).ThenBy(st => st.StationID).ToList();
            if (stations.Count == 0) throw new InvalidOperationException("no eligible station in this system");
            var station = stations[0];
            s.Instances.RemoveAll(i => i.StationId == station.StationID && i.NodeId == sim.NodeId());
            _test = ChainRunner.Start(run, sim, ChainLibrary.Get(arg), station);
            Autotest.Wait(2);
        };
        Autotest.Commands["chain_tostation"] = _ =>
        {
            var sim = RequireSim();
            var st = ChainRunner.FindStation(sim, Test().StationId) ?? throw new InvalidOperationException("the chain station is not in this system");
            float offset = 600f;
            foreach (var ship in sim.Ships.HumanPlayerSignificantShips.ToList())
            {
                Autotest.Teleport(ship, st.DetWorldCenter + new Vector2(offset + ship.WorldBoundingRadius + (st.PhysicalShip?.WorldBoundingRadius ?? 300f), 0));
                offset += 2 * ship.WorldBoundingRadius + 100f;
            }
            Autotest.Wait(3);
        };
        Autotest.Commands["chain_accept"] = _ =>
        {
            var c = Test();
            var st = ChainRunner.FindStation(RequireSim(), c.StationId) ?? throw new InvalidOperationException("the chain station is not in this system");
            var ship = st.PhysicalShip ?? throw new InvalidOperationException("the chain station is in stasis; run chain_tostation first");
            var m = st.GetProvidedMissions()?[c.MissionId ?? throw new InvalidOperationException("no stage offer")] ?? throw new InvalidOperationException("the offer is not in the station's list");
            RequireRun().Game.NetManager.EnqueueInput(new CommMissionsTab.MPAcceptMissionInput(CommMissionsTab.MissionSourceType.Ship, ship, m));
            Autotest.Wait(2);
        };
        Autotest.Commands["chain_abandon"] = _ =>
        {
            var m = RequireRun().Mode.Missions[Test().MissionId ?? throw new InvalidOperationException("no stage mission")] ?? throw new InvalidOperationException("the stage mission is not accepted");
            RequireRun().Game.NetManager.EnqueueInput(new MissionLogTab.MPAbandonMissionInput(m));
            Autotest.Wait(2);
        };
        Autotest.Commands["chain_goto"] = arg =>
        {
            var sim = RequireSim();
            string tag = arg.Length > 0 ? arg : "hc_ch_enemy";
            var target = SimQueries.TaggedShips(sim, new(tag)).FirstOrDefault();
            if (target == default) throw new InvalidOperationException($"no ship tagged {tag}");
            float offset = 900f;
            foreach (var ship in sim.Ships.HumanPlayerSignificantShips.ToList())
            {
                Autotest.Teleport(ship, target.Location + new Vector2(offset, 0));
                offset += 2 * ship.WorldBoundingRadius + 100f;
            }
            Autotest.Wait(3);
        };
        Autotest.Commands["chain_kill"] = arg =>
        {
            var sim = RequireSim();
            int n = 0;
            var tag = new Cosmoteer.Data.ID<Cosmoteer.Generators.Simulation.SimObjectSpawner>(arg.Length > 0 ? arg : "hc_ch_enemy");
            foreach (var t in SimQueries.TaggedShips(sim, tag))
                if (t.Live is { } ship) { sim.Ships.Remove(ship, dispose: true, handleLostShip: false); n++; }
            foreach (var spawner in sim.Stasis.Where(sp => sp.HasTag(tag)).ToList()) { sim.Stasis.RemoveStasisSpawner(spawner); n++; }
            Log.Info($"AUTOTEST removed {n} ships tagged {(arg.Length > 0 ? arg : "hc_ch_enemy")}");
            Autotest.Wait(2);
        };
        Autotest.Commands["chain_pay"] = _ =>
        {
            var c = Test();
            var ship = ChainRunner.FindStation(RequireSim(), c.StationId)?.PhysicalShip ?? throw new InvalidOperationException("the chain station is not live");
            var m = RequireRun().Mode.Missions[c.MissionId ?? throw new InvalidOperationException("no stage mission")] ?? throw new InvalidOperationException("the stage mission is not accepted");
            RequireRun().Game.NetManager.EnqueueInput(new CommMissionsTab.MPMissionPaymentInput(ship, m));
            Autotest.Wait(2);
        };
        Autotest.Commands["chain_result"] = arg =>
        {
            var c = Test();
            if (StageMission() is { } m)
            {
                if (RequireRun().Mode.Missions.ContainsMission(m)) RequireRun().Mode.Missions.RemoveMission(m);
                else ChainRunner.FindStation(RequireSim(), c.StationId)?.GetProvidedMissions()?.RemoveMission(m);
            }
            c.MissionId = null;
            c.PendingResult = arg;
            Autotest.Wait(2);
        };
        Autotest.Commands["chain_jump"] = arg =>
        {
            var c = Test();
            var chain = ChainLibrary.Get(c.ChainId);
            if (chain.Stages.All(s => s.ID != arg.Trim())) throw new InvalidOperationException($"chain {chain.ID} has no stage '{arg.Trim()}'");
            ChainRunner.Advance(RequireRun(), chain, c, arg.Trim());
            Autotest.Wait(1);
        };
        Autotest.Commands["chain_due"] = _ =>
        {
            var c = Test();
            c.Away = true;
            c.DueSeconds = RequireRun().State.GameSeconds;
            Autotest.Wait(2);
        };
        Autotest.Commands["chain_revisit"] = _ =>
        {
            ChainRunner.OnSystemEntered(RequireRun(), firstVisit: false);
            Autotest.Wait(2);
        };
        // chain_reassign: the stations of this system lose their chains and roll again, like on the first visit.
        Autotest.Commands["chain_reassign"] = _ =>
        {
            var node = RequireSim().NodeId();
            RequireRun().State.Chains.Instances.RemoveAll(i => i.NodeId == node);
            RequireRun().State.Chains.AssignedNodes.Remove(node);
            Autotest.Wait(2);
        };
        // Spec S22-1: the page that waits behind another one, and whether a player has the waiting page's ship open in comms.
        Autotest.Fields["ev_parked"] = () => RequireRun().State.Events.Parked is null ? 0 : 1;
        Autotest.Fields["ev_on_screen"] = () => RequireRun().State.Events.Pending?.Carrier is { } id && RequireSim().Ships[id] is { } ship
            && ((Cosmoteer.Modes.Career.CareerSimModeManager)RequireSim().Mode).OpenComms.ContainsKey(ship) ? 1 : 0;
        Autotest.Commands["ev_kill_parked"] = _ =>
        {
            var id = RequireRun().State.Events.Parked?.Carrier ?? throw new InvalidOperationException("no parked page with a carrier");
            var ship = RequireSim().Ships[id] ?? throw new InvalidOperationException("the parked page's ship is not live");
            RequireSim().Ships.Remove(ship, dispose: true, handleLostShip: false);
        };
        // expectwindow <result|page> <title part>: what the event window shows, for a player who has not closed the last result yet.
        Autotest.Commands["expectwindow"] = arg =>
        {
            var parts = arg.Split(' ', 2, StringSplitOptions.TrimEntries);
            if (parts is not ["result" or "page", { Length: > 0 }]) throw new InvalidOperationException("expectwindow needs: result|page title");
            var page = EventView.Current(RequireRun(), RequireSim(), RequireRun().Game.LocalPlayerIndex, lastResultShown: 0); // determinism: autotest helper renders local event view
            string kind = page is null ? "nothing" : page.Choices.Any(c => c.Index < 0) ? "result" : "page";
            Autotest.Check(kind == parts[0] && page!.Title.Contains(parts[1], StringComparison.Ordinal), $"the event window shows {arg} (actual {kind} {page?.Title})");
        };
        Autotest.Commands["chain_mark"] = _ =>
        {
            double marked = Autotest.Fields["chain_reputation"]();
            Autotest.Fields["chain_rep_gain"] = () => Autotest.Fields["chain_reputation"]() - marked;
        };
        Autotest.Commands["expectstage"] = arg =>
        {
            string actual = Test().Ended ? "end" : Test().Stage;
            Autotest.Check(actual == arg, $"chain {Test().ChainId} stage is {arg} (actual {actual})");
        };
        Autotest.Commands["expectchainflag"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool has = Test().Flags.Contains(parts[0]);
            Autotest.Check(has == (parts[1] == "1"), $"chain flag {parts[0]} is {parts[1]} (actual {(has ? 1 : 0)})");
        };
        Autotest.Commands["chainview"] = _ =>
        {
            var m = StageMission() ?? throw new InvalidOperationException("no stage mission");
            var lines = new List<(Halfling.Gui.Components.Text.ITextProvider Text, Halfling.Gui.Components.Text.ITextProvider? Tooltip)>();
            m.GetRewardDisplayLines(lines);
            string name = EventView.Plain(m.NameAndInfo.Text), desc = EventView.Plain(m.Description?.Text ?? "");
            var objectives = new List<Cosmoteer.Modes.Career.Missions.Objectives.Objective.DisplayLine>();
            m.GetObjectiveDisplayLines(objectives);
            Log.Info($"AUTOTEST CHAIN VIEW {name} ({m.Completion})\n{desc}\n  {string.Join("\n  ", lines.Select(l => EventView.Plain(l.Text.Text)))}" +
                     $"\n  {string.Join("\n  ", objectives.Select(o => $"[{o.State}] {EventView.Plain(o.Text.Text)}"))}");
            Autotest.Check(name.Contains("[Chain]") && desc.Length > 0 && lines.Any(l => l.Text.Text.Contains("Story chain")), "the stage offer shows the chain label, a description and the chain line");
        };
        Autotest.Commands["chain_spawnall"] = _ =>
        {
            var run = RequireRun();
            var sim = RequireSim();
            var c = Test();
            var at = ChainRunner.FindStation(sim, c.StationId)?.DetWorldCenter ?? throw new InvalidOperationException("the chain station is not in this system");
            int ok = 0, none = 0;
            foreach (var chain in ChainLibrary.InOrder)
                foreach (var stage in chain.Stages.Where(s => s.Kind == StageKind.Mission))
                {
                    var probe = new ChainInstance { ChainId = chain.ID, NodeId = c.NodeId, StationId = c.StationId, StationPlayerIndex = c.StationPlayerIndex, Stage = stage.ID };
                    ChainRunner.SpawnMission(run, sim, probe, stage, at);
                    if (probe.MissionId is not { } id) { none++; Log.Info($"AUTOTEST CHAIN SPAWN {chain.ID}/{stage.ID}: no mission"); continue; }
                    var m = run.Mode.Missions[id] ?? ChainRunner.FindStation(sim, c.StationId)?.GetProvidedMissions()?[id];
                    Log.Info($"AUTOTEST CHAIN SPAWN {chain.ID}/{stage.ID}: {(m is null ? "queued for the log" : EventView.Plain(m.NameAndInfo.Text))}");
                    ok++;
                }
            Autotest.Check(none == 0, $"every chain mission stage spawns a mission ({ok} spawned, {none} without a mission)");
        };
        Autotest.Fields["chain_terms_heat"] = () =>
            (StageMission() ?? throw new InvalidOperationException("no stage mission")).Rewards.OfType<Contracts.ContractTermsCarrier>().SingleOrDefault()?.FlatHeat ?? -1;
        Autotest.Fields["chain_story"] = () => Test().Story.Count;
        Autotest.Fields["chain_mission"] = () => Test().MissionId is null ? 0 : 1;
        Autotest.Fields["chain_held"] = () => Test().HeldShips.Count;
        Autotest.Commands["chain_guard_goto"] = arg =>
        {
            var sim = RequireSim();
            if (Test().HeldShips.Count > 0) _guard = Test().HeldShips.Keys.Order().First();
            var id = _guard ?? throw new InvalidOperationException("the test chain held no ship");
            var guard = Cosmoteer.Ships.MetaShip.GetInSim(sim, id) ?? throw new InvalidOperationException("the guard is gone");
            float offset = guard.DetWorldBoundingCircle.Radius + 300f;
            foreach (var s in sim.Ships.HumanPlayerSignificantShips.ToList())
            {
                Autotest.Teleport(s, guard.DetWorldCenter + new Vector2(offset + s.WorldBoundingRadius, 0f));
                offset += 2f * s.WorldBoundingRadius + 100f;
            }
            if (arg.Trim().Length > 0 && SimQueries.FirstHumanShip(sim) is { } me)
            {
                me.FocusCamera(playSound: false);
                sim.Camera.ViewController.ZoomToFit(new Vector2(float.Parse(arg.Trim(), System.Globalization.CultureInfo.InvariantCulture)));
            }
            Autotest.Wait(1);
        };
        Autotest.Fields["chain_guard_hostile"] = () =>
        {
            var sim = RequireSim();
            var me = SimQueries.FirstHumanShip(sim) ?? throw new InvalidOperationException("no player ship");
            return SimQueries.TaggedShips(sim, new Cosmoteer.Data.ID<Cosmoteer.Generators.Simulation.SimObjectSpawner>("hc_ch_enemy")).Count(t => t.Live is { } s && s.IsEnemiesWith(me));
        };
        Autotest.Fields["chain_guard_attacks"] = () => RequireSim().Ships.Count(s => !s.IsHumanPlayerShip && !s.IsJunk
            && s.Tags is { } tags && tags.Any(t => t.ToString().StartsWith("hc_ch_", StringComparison.Ordinal))
            && s.Commands.ConfirmedCommands.OfType<Cosmoteer.Ships.Commands.IAttackCommand>().Any(c => c.Target is { IsHumanPlayerShip: true }));
        Autotest.Fields["chain_accepted"] = () => Test().MissionId is { } id && RequireRun().Mode.Missions[id] is not null ? 1 : 0;
        Autotest.Fields["chain_here"] = () => RequireRun().State.Chains.Instances.Count(i => i.NodeId == RequireSim().NodeId());
        Autotest.Fields["chain_nearest"] = () =>
        {
            var sim = RequireSim();
            var at = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships");
            var nearest = ChainRunner.Stations(sim).OrderBy(st => st.DetWorldCenter.DistanceSquaredTo(at)).ThenBy(st => st.StationID).First();
            return RequireRun().State.Chains.Instances.Any(i => i.NodeId == sim.NodeId() && i.StationId == nearest.StationID) ? 1 : 0;
        };
        Autotest.Fields["chain_offers"] = () => ChainRunner.Stations(RequireSim()).Sum(st => st.GetProvidedMissions()?.Count(m => m.MetatypeID == ChainLibrary.Metatype) ?? 0);
        Autotest.Fields["chain_reputation"] = () =>
        {
            var f = Cosmoteer.Factions.FactionRules.GetFaction(Test().StationPlayerIndex) ?? throw new InvalidOperationException("station has no faction");
            return RequireRun().Mode.GetFactionReputation(f.ID);
        };
        Autotest.Fields["chains_loaded"] = () => ChainLibrary.InOrder.Count;
    }
}
