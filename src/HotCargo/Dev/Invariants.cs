using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Commands;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Ships.Parts.Resources;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling.Graphics.Text;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Tech;

namespace HotCargo.Dev;

/// <summary>
/// Spec 990 to 1009: rules that must always hold, checked while the game runs. A broken rule writes
/// "ERROR invariant &lt;name&gt;: &lt;details&gt;" to the log once for each rule and subject. Autotests fail on ERROR lines,
/// and telemetry records every log line, so playtests show them too. Every check only reads the game, so co-op stays in sync.
/// </summary>
public static class Invariants
{
    static readonly HashSet<string> Reported = [];
    static double _sinceCheck;

    /// <summary>Broken rules reported in this game session. For autotests.</summary>
    public static int Broken { get; private set; }

    /// <summary>Test only: rule names that a test breaks on purpose ("invariants_expect"), and how many breaks of them came.</summary>
    static readonly HashSet<string> ExpectedNames = [];
    static int _expected;

    internal static void Register()
    {
        Run.Hooks.Tick += OnTick;
        Autotest.Fields["invariants_broken"] = () => Broken;
        // err_step_fail: adds a sim step that throws in every tick, as a broken rule does. err_step_runs counts its runs.
        int stepRuns = 0;
        Autotest.Fields["err_step_runs"] = () => stepRuns;
        Autotest.Commands["err_step_fail"] = _ =>
        {
            Autotest.RequireRun().Test.ExpectedError = "test step";
            Run.Hooks.Tick += (_, _, _) => Errors.Guard("test step", () => { stepRuns++; throw new InvalidOperationException("test failure"); });
        };
        Autotest.Commands["debug_set"] = arg => Autotest.SetField(Autotest.RequireRun().T.Debug, arg);
        // runhash_mark, then runhash_touch <member>: changes one saved member of the run state that the hand-kept hash did not read.
        // runhash_changed is 1 when the run hash differs from the mark.
        int marked = 0;
        Autotest.Commands["runhash_mark"] = _ => marked = RunHash.Of(Autotest.RequireRun().State);
        Autotest.Fields["runhash_changed"] = () => RunHash.Of(Autotest.RequireRun().State) != marked ? 1 : 0;
        Autotest.Commands["runhash_touch"] = arg =>
        {
            var s = Autotest.RequireRun().State;
            switch (arg)
            {
                case "HeatBuys": s.HeatBuys += 1f; break;
                case "NodeHeat": s.NodeHeat[s.VisitedNodes.First()] = 12.5f; break;
                case "EndReason": s.EndReason += "x"; break;
                case "Tunables": s.Tunables.Heat.HeatPerGameMinute += 1f; break;
                default: throw new InvalidOperationException("runhash_touch needs: HeatBuys|NodeHeat|EndReason|Tunables");
            }
        };
        // runhash_bench: logs the time of one run state hash, and of each member of the run state, most costly first.
        Autotest.Commands["runhash_bench"] = _ =>
        {
            var state = Autotest.RequireRun().State;
            static double Micros(Action a) { a(); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 2000; i++) a(); return sw.Elapsed.TotalMicroseconds / 2000; }
            Log.Info($"AUTOTEST RUNHASH all={Micros(() => RunHash.Of(state)):0.0}us " + string.Join(" ", RunHash.MemberCosts(state, Micros)));
        };
        // invariants_expect <rule>: the test breaks this rule on purpose. Its breaks count in invariants_expected and log no ERROR.
        Autotest.Commands["invariants_expect"] = arg => { lock (Reported) ExpectedNames.Add(arg); };
        Autotest.Fields["invariants_expected"] = () => _expected;
        // simphase_leak state|rand|player|jump: changes the sim from a frame handler outside every sim phase, as a UI bug does (spec
        // 1009). player: a new player state, as the build of a new system makes one. jump: the same, in the first frame of a running node
        // jump, where vanilla builds the next system on a worker thread (issue 386).
        Autotest.Commands["simphase_leak"] = arg =>
        {
            var run = Autotest.RequireRun();
            void NewPlayer() => run.Game.GetPlayerState(LeakPlayerIndex + _leaks++, deterministic: true);
            void InJump()
            {
                if (Run.Current != run) return;
                if (run.Game.IsDoingNodeJump) NewPlayer();
                else Run.OnNextFrame(InJump);
            }
            Run.OnNextFrame(arg switch
            {
                "state" => () => run.State.Notoriety += 1f,
                "rand" => () => run.Game.Sim.Rand.Int32(0, 10),
                "player" => NewPlayer,
                "jump" => InJump,
                _ => throw new InvalidOperationException("simphase_leak needs: state|rand|player|jump"),
            });
        };
        // invariants_check: runs every check now, also while the game is paused.
        Autotest.Commands["invariants_check"] = _ => CheckAll(Run.Current ?? throw new InvalidOperationException("no run"),
            Run.Current.Game.Sim ?? throw new InvalidOperationException("no sim"));
    }

    static bool On => Run.Current?.T.Invariants.Enabled == true;

    /// <summary>simphase_leak player: player indexes far above every vanilla and Hot Cargo allegiance.</summary>
    const int LeakPlayerIndex = 900_000;
    static int _leaks;

    /// <summary>Logs a broken rule once for each name and subject.</summary>
    internal static void Fail(string name, string subject, string details)
    {
        lock (Reported)
        {
            if (ExpectedNames.Contains(name))
            {
                _expected++;
                Log.Info($"invariant {name} broke as the test expects: {details}");
                return;
            }
            if (!Reported.Add($"{name}|{subject}")) return;
            Broken++;
        }
        Log.Error($"invariant {name}: {details}");
    }

    static void OnTick(Run run, SimRoot sim, double dt)
    {
        if (!run.T.Invariants.Enabled) return;
        _sinceCheck += dt;
        if (_sinceCheck < run.T.Invariants.CheckSeconds) return;
        _sinceCheck = 0;
        CheckAll(run, sim);
    }

    static void CheckAll(Run run, SimRoot sim) => Errors.Guard("invariants", () =>
    {
        HeatRange(run);
        TechInVaults(sim);
        TechOnlyHere(run, sim);
        HostilesWaitForTrigger(run, sim);
        MissionPartsNotBuildable();
        MarkersEndWithMission(run, sim);
        MissionsOnMap(run, sim);
        RivalsSymmetric(run, sim);
        HuntersOneSide(sim);
        HomelessCrew(sim);
        MissionTexts(run, sim);
    });

    /// <summary>
    /// Spec 998: the title and description of each mission in the log or an offer list have no unfilled placeholder. The game formats
    /// them with the arguments that the objectives and rewards give, and leaves a "{name}" that no one gives (playtest 2026-11-30:
    /// "{resource_type} Procurement"). This finds it without a board on screen. Reads text only.
    /// </summary>
    static void MissionTexts(Run run, SimRoot sim)
    {
        foreach (var m in run.Mode.Missions.Concat(Contracts.ContractBook.Offers(sim).Select(o => o.Mission)))
            foreach (var text in new[] { m.Name.Text, m.Description?.Text })
                if (text is not null && InvariantsModel.TextProblem(text, xml: true) is { } problem)
                    Fail("shown_text", $"mission {m.MetatypeID}", $"{problem} in mission {m.MetatypeID}: \"{(text.Length > 160 ? text[..160] + "..." : text)}\"");
    }

    /// <summary>
    /// Spec 1971, issue 350: no crew of a side that is not human stand on a live human ship with no home ship. The game culls such crew
    /// only on a wreck (CareerSimModeManager.AllowCullHomelessCrew), so on a player ship they wander for good, and a wander from a tile
    /// with no crew path crashed the game (HomelessJob.GetDestination).
    /// </summary>
    internal static void HomelessCrew(SimRoot sim)
    {
        var game = sim.RequireGame();
        foreach (var ship in sim.Ships.HumanPlayerShips)
            foreach (var crew in ship.Crew.OnShipUnassigned)
                if (crew.Soul.HomeShip is null && !game.Mode.IsHumanPlayerIndex(crew.Soul.PlayerIndex))
                    Fail("homeless_crew", $"{ship.UniqueID}/{crew.Soul.UniqueID}",
                        $"{ship.Metadata.PlainShipName} (player {ship.Metadata.PlayerIndex}) carries crew {crew.Soul.Name} of player " +
                        $"{crew.Soul.PlayerIndex} with no home ship; the game never culls them there");
    }

    /// <summary>
    /// Spec 1002: a hunter that the mod spawns has no human player index and is an enemy of every human ship. Players can take a
    /// hunter over later; that does not break the rule. Runs in the sim tick at each spawn.
    /// </summary>
    internal static void HunterSpawned(Ship hunter)
    {
        if (!On || hunter.Sim is not { } sim) return;
        var friends = sim.Ships.HumanPlayerSignificantShips.Where(h => !h.IsEnemiesWith(hunter)).Select(h => h.Metadata.PlainShipName).ToList();
        if (!hunter.IsHumanPlayerShip && friends.Count == 0) return;
        Fail("hunter_spawn_hostile", hunter.UniqueID.ToString(),
            $"new hunter {hunter.Metadata.PlainShipName} has player index {hunter.Metadata.PlayerIndex} (human: {hunter.IsHumanPlayerShip}) " +
            $"and is not an enemy of [{string.Join(", ", friends)}]");
    }

    /// <summary>
    /// Spec 33, 1003: the hunters of a system, live and in stasis, are one side with one player index. Wrecks and hunter ships that the
    /// players took over do not count.
    /// </summary>
    static void HuntersOneSide(SimRoot sim)
    {
        if (sim.Mode is not Cosmoteer.Modes.Career.CareerSimModeManager career) return;
        var sides = Hunters.HunterSpawner.SideIndexes(sim, career);
        if (sides.Count > 1) Fail("hunter_one_side", string.Join("/", sides), $"hunters in this system have {sides.Count} player indexes: [{string.Join(", ", sides)}]");
    }

    /// <summary>Spec 29, 993: heat stays in 0 to 100, and the started stages are the stages that the heat reached.</summary>
    static void HeatRange(Run run)
    {
        var s = run.State;
        if (s.Heat is < 0f or > HeatModel.MaxHeat || float.IsNaN(s.Heat))
            Fail("heat_range", "range", $"heat {s.Heat} is outside 0 to {HeatModel.MaxHeat}");
        int reached = HeatModel.StagesReached(s.Heat, run.T.Heat.Thresholds());
        if (s.StagesStarted != reached)
            Fail("heat_stages", $"{s.StagesStarted}/{reached}", $"{s.StagesStarted} stages started, but heat {s.Heat:0.0} reached {reached}");
    }

    /// <summary>
    /// Spec 991, 1543: on human ships tech sits in Tech Vaults and normal storage, so the stored tech that the game's resource
    /// manager counts equals the units in the vault grids and the storage tiles (the units that the art shows).
    /// </summary>
    static void TechInVaults(SimRoot sim)
    {
        foreach (Ship ship in Vaults.HumanShips(sim).OrderBy(s => s.UniqueID))
        {
            int stored = ship.Resources.GetResourceTotal(Vaults.TechId, includeStored: true, includeCarried: false);
            int held = Vaults.StoredTech(ship);
            if (stored != held)
                Fail("tech_count", $"{ship.UniqueID}/{stored}/{held}",
                    $"{ship.Metadata.PlainShipName}: the game counts {stored} stored tech, but its vaults and storage hold {held}");
        }
    }

    /// <summary>
    /// Spec 1008, 2520: a move to another system loses the tech that stays, so no tech that hunters or friendly ships hold, and no
    /// waiting tech, belongs to another system. A waiting ship that just arrived keeps its old system until the next VaultWait tick.
    /// </summary>
    static void TechOnlyHere(Run run, SimRoot sim)
    {
        var here = sim.NodeId();
        var t = run.State.Tech;
        var elsewhere = t.HunterHeld.Where(h => h.Node != here).Select(h => $"hunter {h.ShipName}")
            .Concat(run.State.Diplomacy.Held.Where(h => h.Node != here).Select(h => $"holder {h.ShipName}"))
            .Concat(t.Waiting.Where(w => w.Node != here && sim.Ships[w.Ship] is null && !run.Game.ShipsInJumpLimbo.Any(s => s.UniqueID == w.Ship))
                .Select(w => $"waiting on {w.ShipName}"))
            .ToList();
        if (elsewhere.Count > 0)
            Fail("tech_elsewhere", string.Join("/", elsewhere), $"tech of another system is still in the run state: {string.Join(", ", elsewhere)}");
    }

    /// <summary>
    /// Spec 994, 995: a Hot Cargo hostile ship attacks the players only after its trigger. A chain ship (tag hc_ch_*) with the hunter AI
    /// waits until a chain mission is in progress: a stage mission of this system that the players accepted, or a Return or Arrival
    /// mission, which goes straight to the log. A ship of a stage offer, with any AI, waits for the accept (spec 2300). After its stage
    /// ends, a guard with the vanilla Normal AI may defend its post like a vanilla bounty guard.
    /// A hunter waits until heat is above 0 and a stage started, or a hunter wave spawned.
    /// Limit: "attacks" means an attack command on a human ship. A weapon that fires at a ship in range without a command
    /// does not count. Revisit if a playtest shows hits from ships that have no attack command.
    /// </summary>
    static void HostilesWaitForTrigger(Run run, SimRoot sim)
    {
        bool chainAccepted = ChainMissionInProgress(run);
        var held = run.State.Chains.Instances.SelectMany(c => c.HeldShips.Keys).ToHashSet();
        // A wave in this session (a stage, a strike wave, an informant, an event or a test command) is the trigger too.
        bool hunterTrigger = (run.State.Heat > 0f && run.State.StagesStarted > 0) || Hunters.HunterSpawner.WavesSpawned > 0;
        foreach (Ship ship in sim.Ships)
        {
            if (ship.IsHumanPlayerShip || ship.IsJunk || ship.Tags is not { Count: > 0 } tags) continue;
            bool chain = held.Contains(ship.UniqueID)
                || !chainAccepted && Ai.AiGate.IsHunterAi(ship) && tags.Any(t => t.ToString().StartsWith("hc_ch_", StringComparison.Ordinal));
            bool hunter = !hunterTrigger && ship.HasTag(Hunters.HunterSpawner.HunterTag);
            if (!chain && !hunter) continue;
            if (AttackTarget(ship) is not { } target) continue;
            string what = chain ? "chain ship attacks before its stage mission is accepted" : "hunter attacks before a stage at heat above 0 and before any hunter wave";
            Fail(chain ? "hostile_chain_trigger" : "hostile_hunter_trigger", ship.UniqueID.ToString(),
                $"{what}: {ship.Metadata.PlainShipName} [{string.Join(" ", tags)}] targets {target.Metadata.PlainShipName}; " +
                $"heat {run.State.Heat:0.0}, stages {run.State.StagesStarted}, run seconds {run.State.GameSeconds:0}");
        }
    }

    static Ship? AttackTarget(Ship ship) =>
        ship.Commands.ConfirmedCommands.OfType<IAttackCommand>().Select(c => c.Target).FirstOrDefault(t => t is { IsHumanPlayerShip: true });

    /// <summary>Every chain mission has the HotCargoChain metatype: stage missions that the players accepted, and Return and Arrival missions.</summary>
    static bool ChainMissionInProgress(Run run) =>
        run.Mode.Missions.Any(m => m.MetatypeID == Chains.ChainLibrary.Metatype && m.Completion == CompletionState.InProgress);

    static readonly ID<Cosmoteer.Ships.Parts.PartCategory> MissionOnly = new("hc_mission_only");
    static bool _partsChecked;

    /// <summary>
    /// Spec 1973: a part with the tag hc_mission_only (its TypeCategories) is not buildable (vanilla IsBuildable = false), and every Hot
    /// Cargo part that is not buildable has the tag. So the tag is the one list, read from the rules, and the next mission part cannot
    /// slip into the build menu. The rules do not change during a run, so it checks once for each game session.
    /// </summary>
    internal static void MissionPartsNotBuildable(bool force = false)
    {
        if (_partsChecked && !force) return;
        _partsChecked = true;
        foreach (var part in Cosmoteer.GameApp.Rules.Ships.SelectMany(s => s.Parts).DistinctBy(p => p.ID).OrderBy(p => p.ID.ToString(), StringComparer.Ordinal))
        {
            bool tagged = part.TypeCategories?.Contains(MissionOnly) == true;
            if (tagged && part.IsBuildable)
                Fail("mission_part_buildable", part.ID.ToString(), $"{part.ID} has the tag {MissionOnly} but is buildable; set IsBuildable = false in its rules");
            else if (!tagged && !part.IsBuildable && part.ID.ToString().StartsWith("yarden_zamir.", StringComparison.Ordinal))
                Fail("mission_part_buildable", part.ID.ToString(), $"{part.ID} is not buildable but has no tag {MissionOnly}; add it to TypeCategories");
        }
    }

    static readonly HashSet<ObjectID> _missionMarkers = [];
    static readonly Dictionary<ObjectID, int> _strayMarkerChecks = [];

    /// <summary>
    /// Spec 996: a mission marker (a target area marker that a mission owns, MissionMarkers.Of) goes with its objective. A marker that an
    /// objective owned at an earlier check and that no objective in progress or offer owns for two checks in a row stayed after its
    /// objective ended. A marker that the rules spawned for a mission (MissionMarkers.MissionTags) counts too, also when no mission ever
    /// named it: a mission spawner that dropped its offer left it behind (playtest 2026-11-30). Map rings that a mission only uses (belt
    /// passes) are never mission markers. Limit: a marker of a C# objective whose mission ends before its first check is not seen.
    /// Revisit if a mission can end within a second of its offer.
    /// </summary>
    static void MarkersEndWithMission(Run run, SimRoot sim)
    {
        // An objective still in progress owns its markers; an ended objective's markers go even while its mission waits for pay.
        var owned = run.Mode.Missions.SelectMany(Missions.MissionMarkers.LiveOf)
            .Concat(Contracts.ContractBook.Offers(sim).Select(o => o.Mission).SelectMany(Missions.MissionMarkers.Of)).ToHashSet();
        _missionMarkers.UnionWith(owned);
        // A marker that the rules spawned for a mission counts from its first check, also when no mission ever named it (a dropped offer).
        var tags = Missions.MissionMarkers.MissionTags(sim);
        _missionMarkers.UnionWith(sim.Doodads.OfType<POIDoodad>()
            .Where(p => p.Rules.ID == Missions.MissionMarkers.TargetArea && p.Tags is { } t && t.Overlaps(tags)).Select(p => p.UniqueID));
        var seen = new HashSet<ObjectID>();
        foreach (var id in _missionMarkers.ToList())
        {
            if (sim.Doodads[id] is not POIDoodad poi || poi.Rules.ID != Missions.MissionMarkers.TargetArea)
            {
                // Gone, or a marker of another system (object IDs belong to one system).
                if (sim.Doodads[id] is null) continue;
                _missionMarkers.Remove(id);
                continue;
            }
            if (owned.Contains(id)) continue;
            seen.Add(id);
            int n = _strayMarkerChecks.GetValueOrDefault(id) + 1;
            _strayMarkerChecks[id] = n;
            if (n < 2) continue;
            var ended = run.Mode.Missions.Where(m => m.Completion != CompletionState.InProgress).Select(m => $"{m.MetatypeID} {m.Completion}");
            Fail("mission_marker", id.ToString(),
                $"marker {id} ({poi.XmlSafeCustomName ?? poi.Rules.ID.ToString()}) at {poi.WorldLocation} belongs to no mission in progress; ended missions: [{string.Join(", ", ended)}]");
        }
        foreach (var id in _strayMarkerChecks.Keys.Where(k => !seen.Contains(k)).ToList()) _strayMarkerChecks.Remove(id);
    }

    static readonly Dictionary<ObjectID, int> _offMapChecks = [];

    /// <summary>
    /// Spec 1972: a mission in progress with an active Hot Cargo objective in this system shows on the system map: a discovered or
    /// explored target area marker that the mission names (its own marker, or the shared area ring of spec 2293), a station that it
    /// names, or a ship that it names on the local radar (MissionMarkers.Shown). Three checks in a row without one break the rule, so a
    /// ring that the next update places does not count as missing.
    /// </summary>
    static void MissionsOnMap(Run run, SimRoot sim)
    {
        ObjectID here = sim.NodeId();
        List<POIDoodad>? pois = null;
        var seen = new HashSet<ObjectID>();
        foreach (Mission m in run.Mode.Missions)
        {
            if (m.Completion != CompletionState.InProgress) continue;
            var objectives = Missions.MissionMarkers.ActiveHotCargo(run.Game, m, here).ToList();
            if (objectives.Count == 0) continue;
            pois ??= sim.Doodads.OfType<POIDoodad>().ToList();
            if (Missions.MissionMarkers.Shown(sim, m, pois)) continue;
            seen.Add(m.MissionID);
            int n = _offMapChecks.GetValueOrDefault(m.MissionID) + 1;
            _offMapChecks[m.MissionID] = n;
            if (n < 3) continue;
            Fail("mission_on_map", m.MissionID.ToString(),
                $"mission {m.MetatypeID} {m.MissionID} shows nothing on the map; active objectives here: " +
                string.Join(", ", objectives.Select(o => $"{o.GetType().Name} area {o.GetAreaLocation(run.Game)?.ToString() ?? "none"}")));
        }
        foreach (var id in _offMapChecks.Keys.Where(k => !seen.Contains(k)).ToList()) _offMapChecks.Remove(id);
    }

    /// <summary>
    /// Spec 103, 997: rivals are symmetric. When accepting A dismisses B, accepting B dismisses A. One offer can sit in several lists
    /// as copies with the same MissionID, so offers compare by MissionID, and an offer never names its own MissionID.
    /// </summary>
    static void RivalsSymmetric(Run run, SimRoot sim)
    {
        if (!run.T.Contracts.RivalsEnabled) return;
        var checkedIds = new HashSet<ObjectID>();
        foreach (var (m, _) in Contracts.ContractBook.Offers(sim))
        {
            if (!checkedIds.Add(m.MissionID)) continue;
            foreach (var (rival, _) in Contracts.ContractBook.RivalsOf(run, sim, m))
            {
                bool namesBack = Contracts.ContractBook.RivalsOf(run, sim, rival).Any(r => r.Mission.MissionID == m.MissionID);
                if (namesBack && rival.MissionID != m.MissionID) continue;
                Fail("rival_symmetric", $"{m.MissionID}/{rival.MissionID}",
                    $"offer {m.MetatypeID} {m.MissionID} names rival {rival.MetatypeID} {rival.MissionID}, which does not name it back " +
                    $"(group '{Contracts.ContractBook.Preview(run, m)?.RivalGroup}')");
            }
        }
    }

    /// <summary>
    /// Spec 65, 992: a vault loses tech only when it is destroyed. A health change that leaves the vault standing costs no tech.
    /// The prefix runs before every other patch and the postfix after them, so the check sees the result of all of them.
    /// </summary>
    [HarmonyPatch(typeof(Part), "OnHealthChanged")]
    static class VaultHitPatch
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(Part __instance, out int __state) => __state = Grid(__instance)?.Resources ?? -1;

        [HarmonyPriority(Priority.Last)]
        static void Postfix(Part __instance, int oldHealth, int newHealth, int __state) => Errors.Guard("invariant vault hit", () =>
        {
            if (__state < 0 || newHealth == 0 || !On || Grid(__instance) is not { } grid) return;
            if (grid.Resources == __state) return;
            Fail("vault_hit", $"{__instance.Ship?.UniqueID}/{__instance.Location}/{oldHealth}/{newHealth}",
                $"vault at {__instance.Location} on {__instance.Ship?.Metadata.PlainShipName}: health {oldHealth} -> {newHealth} of {__instance.Rules.MaxHealth} " +
                $"left it standing, but its tech changed {__state} -> {grid.Resources}");
        });

        static TypedResourceGrid? Grid(Part part) =>
            part.Rules.ID == Vaults.VaultId ? part.Components.OfType<TypedResourceGrid>().FirstOrDefault(g => g.ResourceType == Vaults.TechId) : null;
    }

    /// <summary>
    /// Spec 999: every heat change comes from a documented source. Telemetry names the source (TELEMETRY.md, Sources and causes);
    /// a change that matches no source rule gets the caller type as its source, and that breaks the rule.
    /// Limit: it runs only while the Telemetry Heat category is on. Revisit if play turns telemetry off.
    /// </summary>
    internal static void HeatSource(string source, string? caller, float delta)
    {
        if (!On || delta == 0f || Telemetry.TelemetryPatches.IsKnownSource(source)) return;
        Fail("heat_source", source, $"heat changed by {delta:0.###} from an undocumented source '{source}' (caller {caller})");
    }

    /// <summary>
    /// Spec 998: shown text has no raw markup and no unfilled placeholder. A text that a renderer gets is checked at the end of
    /// the frame, after the widget set its XML switch. GUI only: it reads widgets and never touches the sim.
    /// </summary>
    static class ShownText
    {
        // A worker thread sets texts too (a co-op resync or join, a save dropped on the window builds GUI there), while the frame
        // end enumerates the set: every access holds the lock.
        static readonly HashSet<TextRenderer> Pending = [];
        static readonly Lock Gate = new();

        static bool _subscribed;

        internal static void Add(TextRenderer r)
        {
            if (!On) return;
            lock (Gate)
            {
                // The frame director does not exist yet when the mod boots, so the check subscribes at the first shown text.
                if (!_subscribed)
                {
                    Halfling.App.Director.FrameEnded += (_, _) => CheckPending();
                    _subscribed = true;
                }
                Pending.Add(r);
            }
        }

        internal static void CheckPending()
        {
            TextRenderer[] batch;
            lock (Gate)
            {
                if (Pending.Count == 0) return;
                batch = [.. Pending];
                Pending.Clear();
            }
            foreach (var r in batch)
                if (InvariantsModel.TextProblem(r.Text, r.XmlFormatting) is { } problem)
                    Fail("shown_text", r.Text, $"{problem}: \"{(r.Text.Length > 160 ? r.Text[..160] + "..." : r.Text)}\"");
        }
    }

    /// <summary>A new text, or a switch of the XML formatting, queues the renderer for the check at the end of the frame.</summary>
    [HarmonyPatch]
    static class TextSetPatch
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods() =>
        [
            AccessTools.PropertySetter(typeof(TextRenderer), nameof(TextRenderer.Text)),
            AccessTools.PropertySetter(typeof(TextRenderer), nameof(TextRenderer.XmlFormatting)),
        ];

        static void Postfix(TextRenderer __instance)
        {
            if (__instance.Text is { Length: > 0 } text && text.AsSpan().IndexOfAny("<{&") >= 0) ShownText.Add(__instance);
        }
    }
}
