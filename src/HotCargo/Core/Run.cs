using Cosmoteer.Game;
using Cosmoteer.Modes.Career;
using Cosmoteer.Simulation;
using Halfling.Events;
using Halfling.Random;

namespace HotCargo.Core;

/// <summary>
/// The Hot Cargo state of the running career game. One instance for each game.
/// Simulation logic runs only from deterministic sources: sim ticks, fame changes and system switches.
/// </summary>
public sealed class Run
{
    public static Run? Current { get; private set; } // static-state: active Run singleton, replaced on Start and cleared on Stop

    /// <summary>Area hooks. Each area sets its hook in its Register method, called from Mod.Boot.</summary>
    public static class Hooks
    {
        /// <summary>Counts tech units that human players hold in the current simulation. Set by the Tech area.</summary>
        public static Func<SimRoot, int> CountFleetTech = _ => 0;
        /// <summary>Runs inside the sim tick when heat crosses a stage threshold. Arguments: run, sim, stage index.</summary>
        public static event Action<Run, SimRoot, int>? StageStarted;
        /// <summary>Runs inside the sim tick for each repeat wave of the last stage.</summary>
        public static event Action<Run, SimRoot>? StrikeWave;
        /// <summary>
        /// Runs when the players leave a system for another one, inside CareerGameModeManager.OnSwitchingSimulation: every machine runs it
        /// at the same point, after the synchronized jump signals. Argument: the old sim. It holds only what stays: the ships that jump
        /// are in the new sim already. The old sim is archived before this hook; GameSimArchive keeps that copy.
        /// </summary>
        public static event Action<Run, SimRoot>? SystemLeaving;
        /// <summary>Runs after the players switch to another system. Argument firstVisit.</summary>
        public static event Action<Run, bool>? SystemEntered;
        /// <summary>Runs once per new career, after the starting ship exists.</summary>
        public static event Action<Run>? NewRunStarted;
        /// <summary>Runs at every game start: a new career, a load, a co-op join or resync. Before the run's first tick.</summary>
        public static event Action<Run>? GameStarted;
        /// <summary>Runs inside each sim tick while the run is Running, after FleetTech is updated. Arguments: run, sim, tick seconds.</summary>
        public static event Action<Run, SimRoot, double>? Tick;
        /// <summary>Runs once when the run is won or lost, after State.Result and State.EndReason are set. Sim logic.</summary>
        public static event Action<Run>? RunEnded;
        /// <summary>
        /// Factors on the heat multiplier (spec 24, 25, 681): each area adds its own step to the breakdown and chains the step before it.
        /// The RunModes area adds the difficulty heat rate.
        /// </summary>
        public static Action<Run, Breakdown> HeatMultiplierTerms = (_, _) => { };
        /// <summary>
        /// Factors on time heat (spec 24, 2582): each area adds its own step to the breakdown, and chains the step before it.
        /// The Factions area adds the zone, the Debt area the debt.
        /// </summary>
        public static Action<Run, Breakdown> TimeHeatTerms = (_, _) => { };
        /// <summary>True when a mission is a Hot Cargo chain stage. Set by the Chains area.</summary>
        public static Func<Cosmoteer.Modes.Career.Missions.Mission, bool> IsChainMission = _ => false;
        /// <summary>Spec 2555: the sector of the run (1 = the start). The Journey area sets it from the run map; else the sector index.</summary>
        public static Func<Run, int> Step = run => run.State.SectorIndex;
        /// <summary>Spec 2555: the sectors of the run, the start and the Buyer counted. The Journey area sets it from the run map.</summary>
        public static Func<Run, int> Steps = run => run.T.Journey.RunSectorCount;
        /// <summary>
        /// Spec 2555, 2700: the sector (run map step) of a system, or null when the run has no run map. A system whose sector is below
        /// Step is behind the players. The Journey area sets it from the run map.
        /// </summary>
        public static Func<Run, Cosmoteer.GalaxyMap.MapNode, int?> SectorOf = (_, _) => null;
        /// <summary>Starts the hunter response of a heat stage by name, without the stage itself (spec 2560). Set by the Hunters area.</summary>
        public static Action<Run, SimRoot, string> StartHunterResponse = (_, _, name) =>
            throw new InvalidOperationException($"no hunter area to start the response '{name}'");
        /// <summary>Factor on notoriety gains in the current system (spec 19). Set by the Factions area: corporate ally space.</summary>
        public static Func<Run, float> NotorietyFactor = _ => 1f;
        /// <summary>Share of the heat that stays after the system switch that runs now (spec 28). The Factions area sets it per jump kind (spec 650).</summary>
        public static Func<Run, float> JumpHeatKept = run => run.T.Heat.HeatCarryOverFraction;
        /// <summary>True while every heat gain is blocked; losses still apply (spec 921). Set by the Pursuit area: the network outage.</summary>
        public static Func<Run, bool> HeatGainsBlocked = _ => false;
        /// <summary>Runs inside AddHeat for each gain that HeatGainsBlocked dropped. Arguments: run, the dropped amount.</summary>
        public static event Action<Run, float>? HeatGainBlocked;
        /// <summary>Factor on StrikeWaveIntervalSeconds (spec 30). Set by the Pursuit area: longer early in the run (spec 901).</summary>
        public static Func<Run, float> StrikeWaveIntervalFactor = _ => 1f;
        /// <summary>
        /// Steps of the score of requirement 7 after money and held units (spec 1411, 2590): each area adds its own step and chains the
        /// step before it. Set by the Debt area.
        /// </summary>
        public static Action<Run, Breakdown> ScoreTerms = (_, _) => { };
        /// <summary>
        /// Spec 7, 10: sets State.Score and State.ScoreParts from the run now. Win and Lose call it before RunEnded, so every run end has
        /// a score. Set by the Journey area. Sim logic.
        /// </summary>
        public static Action<Run> SetScore = _ => { };

        /// <summary>Runs in each UI frame of the run. UI only: change the sim only through MP inputs or the single-player tunables path.</summary>
        public static event Action<Run>? Frame;
        /// <summary>Runs after new tunables replace the old ones: in the host's MP input on every machine, or at the single-player reload.</summary>
        public static event Action<Run>? TunablesApplied;

        /// <summary>In autotests the sim phase check (spec 1009) runs after each handler, so a broken rule names the handler.</summary>
        internal static void RaiseFrame(Run r) => Each(Frame, h =>
        {
            h(r);
            if (Dev.Autotest.IsActive) SimPhase.Checkpoint($"frame hook {h.Method.DeclaringType?.Name}.{h.Method.Name}");
        });
        internal static void RaiseTunablesApplied(Run r) => Each(TunablesApplied, h => h(r));
        internal static void RaiseGameStarted(Run r) => Each(GameStarted, h => h(r));
        internal static void RaiseRunEnded(Run r) => Each(RunEnded, h => h(r));
        internal static void RaiseStageStarted(Run r, SimRoot s, int i) => Each(StageStarted, h => h(r, s, i));
        internal static void RaiseStrikeWave(Run r, SimRoot s) => Each(StrikeWave, h => h(r, s));
        internal static void RaiseSystemLeaving(Run r, SimRoot old) => Each(SystemLeaving, h => h(r, old));
        internal static void RaiseSystemEntered(Run r, bool first) => Each(SystemEntered, h => h(r, first));
        internal static void RaiseNewRunStarted(Run r) => Each(NewRunStarted, h => h(r));
        internal static void RaiseTick(Run r, SimRoot s, double dt) => Each(Tick, h => h(r, s, dt));
        internal static void RaiseHeatGainBlocked(Run r, float amount) => Each(HeatGainBlocked, h => h(r, amount));

        /// <summary>Calls each handler on its own, so a failure in one area does not skip the hooks of the other areas.</summary>
        static void Each<T>(T? hooks, Action<T> call) where T : Delegate
        {
            if (hooks is null) return;
            foreach (T h in hooks.GetInvocationList().Cast<T>())
                Errors.Guard($"hook {h.Method.DeclaringType?.Name}.{h.Method.Name}", () => call(h));
        }
    }

    public GameRoot Game { get; }
    public CareerGameModeManager Mode { get; }
    public RunState State { get; }
    public Tunables T => State.Tunables;
    public bool IsMultiplayer => Game.NetManager.IsMultiplayer;

    /// <summary>
    /// Run-scoped test overrides set by autotest commands. Each <see cref="Run"/> starts with a fresh instance, and
    /// <see cref="Dev.Autotest"/> resets it at step boundaries so overrides never leak across runs or steps.
    /// Uses area-neutral types so Core takes no area dependencies.
    /// </summary>
    public sealed class TestOverrides
    {
        // Sim-affecting overrides (reset on new Run, CloseStep, and co-op mpstep on every machine).
        public (bool Hit, int Outcome)? ContentForced;
        public string? ExpectedError;
        public bool VanillaGuardExpectHit;
        public bool DebtHelpOnInTests;
        public string? EventForcedPick;
        public int? EventForcedOutcome;
        public (string Kind, int Loot)? HulkForced;
        public int? ItemForcedContent;
        public bool? PatrolListenForced;
        public Cosmoteer.GalaxyMap.MapNode? LockdownTestClosed;
        public int? EnemyScaleTestPlayers;
        public float? SettleForcedRoll;
        public bool ShipTacticsVanillaRead;
        public int? PresenceForcedOption;
        public readonly List<(Halfling.Geometry.Vector2 Center, float KillRadius, float EdgeRadius)> HeatZoneTestSuns = [];

        // Local UI / profiler overrides (reset on new Run and CloseStep; kept across delayed mpstep so host commands
        // right after "step" such as "selfprof on" are not cleared when the barrier input runs ticks later).
        public bool SimPhaseAsInPlay;
        public bool EventDialogPauseInAutotest;

        /// <summary>Resets all sim-affecting overrides (called on every machine at co-op mpstep boundaries).</summary>
        public void ResetSim()
        {
            ContentForced = null;
            ExpectedError = null;
            VanillaGuardExpectHit = false;
            DebtHelpOnInTests = false;
            EventForcedPick = null;
            EventForcedOutcome = null;
            HulkForced = null;
            ItemForcedContent = null;
            PatrolListenForced = null;
            LockdownTestClosed = null;
            EnemyScaleTestPlayers = null;
            SettleForcedRoll = null;
            ShipTacticsVanillaRead = false;
            PresenceForcedOption = null;
            HeatZoneTestSuns.Clear();
        }

        /// <summary>Resets every override (called at autotest step boundaries).</summary>
        public void Reset()
        {
            ResetSim();
            SimPhaseAsInPlay = false;
            EventDialogPauseInAutotest = false;
        }
    }

    public TestOverrides Test { get; } = new();

    ObjectID? _nodeBeforeSwitch;
    EventHandler<ValueChangedEventArgs<int>>? _fameChanged;

    /// <summary>A new multiplayer run waits for the host to send its tunables (TunablesInput). Local, not saved.</summary>
    internal bool HostTunablesPending;

    /// <summary>Host only: the last tunables that the host sent and that did not execute yet. The settings menu shows and edits these. Local, not saved.</summary>
    internal TunablesFile.Loaded? HostSent;

    /// <summary>
    /// Host only: tunables inputs sent and not executed yet (TunablesInput).
    /// Limit: this assumes that the host's own inputs always execute. Revisit if a resync can drop them.
    /// </summary>
    internal int HostSendsInFlight;

    /// <summary>The tunables that the next change starts from: the host's last sent values while they travel, else the values in effect.</summary>
    internal (Tunables Values, string Hash) LatestTunables => HostSent is { } s ? (s.Values, s.Hash) : (T, State.TunablesHash);

    Run(GameRoot game, CareerGameModeManager mode, RunState state)
    {
        Game = game;
        Mode = mode;
        State = state;
    }

    /// <summary>State read from the save by the load constructor patch, waiting for OnGameStarting.</summary>
    internal static RunState? PendingLoadedState; // static-state: save-load handoff consumed and cleared immediately in Run.Start

    internal static void Start(CareerGameModeManager mode, bool loaded)
    {
        Current = null;
        RunState? state = loaded ? PendingLoadedState : null;
        PendingLoadedState = null;
        if (!Activation.IsModEnabled())
        {
            Log.Info("Hot Cargo mod is not enabled in the game's mod list; staying inactive");
            return;
        }
        // A save from before the mod was enabled has no state. The run then starts at this point of the career, like a new run.
        bool newRun = state is null;
        if (state is null)
        {
            if (loaded) Log.Info("save has no Hot Cargo state; a new run starts at this point of the career");
            state = new RunState();
            // In multiplayer each machine builds the new game itself and has its own tunables.rules. So every machine starts
            // with the defaults, and the host sends its file as an MP input on its first frame (TunablesInput).
            var file = mode.Game.NetManager.IsMultiplayer ? null : TunablesFile.Read();
            if (file is not null) { state.Tunables = file.Values; state.TunablesHash = file.Hash; }
            else state.TunablesHash = "defaults";
        }
        // A loaded co-op game keeps the tunables of its save (spec 60): only a later write of the host's file changes them.
        if (mode.Game.NetManager.IsMultiplayer) TunablesFile.MarkSeen();
        var run = new Run(mode.Game, mode, state) { HostTunablesPending = newRun && mode.Game.NetManager.IsMultiplayer };
        Current = run;
        // Validates the vanilla tier table now, so that a data problem shows at game start and not mid-run.
        GameData.StandardMissionFame(1);
        GameData.TierValueMaximum(1);
        // The boot check of the defaults runs before the game rules load, so the checks against the rules (nebula types, difficulty
        // levels) run here for the tunables of this run. A failure shows in the overlay; the run goes on.
        Errors.Guard("tunables check", () => TunablesFile.Validate(run.T));
        run.State.VisitedNodes.Add(mode.Game.CurrentMapNode.UniqueID);
        mode.Game.EventHub.Tick += run.OnTick; // guard: OnTick guards each step itself (State.GameSeconds must count on)
        mode.Game.EventHub.PlayerFameChanged += run._fameChanged = Errors.Guarded<ValueChangedEventArgs<int>>("fame heat", run.OnFameChanged);
        mode.Game.Popping += (_, _) => Stop(mode.Game);
        Log.Info($"run active: loaded={loaded} sector={state.SectorIndex} heat={state.Heat:0.0} tunables={state.TunablesHash} mp={run.IsMultiplayer}");
        Hooks.RaiseGameStarted(run);
        if (newRun) Hooks.RaiseNewRunStarted(run);
    }

    internal static void Stop(GameRoot game)
    {
        if (Current?.Game != game) return;
        game.EventHub.Tick -= Current.OnTick;
        game.EventHub.PlayerFameChanged -= Current._fameChanged;
        Current = null;
    }

    public bool PressureActive => State.Result == RunResult.Running && State.HeatEnabled;

    public int CurrentTier => Mode.CurrentMapNodeData.TierRange?.Min ?? 1;

    /// <summary>Spec 2555: the sector of the run (1 = the start, Steps = the Buyer).</summary>
    public int Step => TestStep ?? Hooks.Step(this);

    /// <summary>Tests: the step that "sectorindex" sets, so a test can stand in a later sector of the run map.</summary>
    internal int? TestStep;

    /// <summary>Spec 2555: the sectors of the run.</summary>
    public int Steps => Hooks.Steps(this);

    /// <summary>Spec 2555: run progress from 0 at the start to 1 at the Buyer (hunter waves and the Pursuit ramp read it).</summary>
    public float Progress => RunModel.Progress(Step, Steps);

    /// <summary>
    /// A seeded roll for this run and sector (galaxy seed, sector index, salt): the same on every machine, after a load and whatever
    /// number of sim ticks ran before. Use it for world rolls that sim.Rand would make depend on frame timing.
    /// </summary>
    public FastRand SectorRand(ulong salt) =>
        new(unchecked((ulong)Mode.Init.RandSeed * 0x9E37_79B9_7F4A_7C15UL + (ulong)State.SectorIndex), salt);

    void OnTick(object? sender, SimRoot sim)
    {
        if (sim != Game.Sim || State.Result != RunResult.Running) return;
        double dt = sim.FixedUpdater.Interval.Seconds;
        // Outside every guard: a resting step (Errors.Guard) ends when State.GameSeconds passes its time.
        State.GameSeconds += dt;
        Errors.Guard("fleet tech count", () =>
        {
            State.FleetTech = Hooks.CountFleetTech(sim);
            if (CurrentTier > State.PeakTier) State.PeakTier = CurrentTier;
        });
        Hooks.RaiseTick(this, sim, dt);
        Errors.Guard("heat tick", () =>
        {
            if (State.HeatBuys > 0f) State.HeatBuys = HeatModel.BuyDecay(State.HeatBuys, dt, T.Heat.HeatBuyHalfLifeMinutes);
            if (State.Result != RunResult.Running || !State.HeatEnabled) return;
            AddHeat(TimeHeatPerMinute(State.FleetTech) * (float)(dt / 60.0), sim);
            TickStrikeWaves(sim, dt);
        });
    }

    /// <summary>Time heat per game minute with this fleet tech count, in the current system (spec 24, 2582).</summary>
    public float TimeHeatPerMinute(int fleetTech) => (float)TimeHeat(fleetTech).Total;

    /// <summary>
    /// Spec 24, 2582: the steps of the time heat rate: the base, the heat multiplier, then the factors of the areas. The sim tick and
    /// the heat rate tooltip both use it.
    /// </summary>
    public Breakdown TimeHeat(int fleetTech)
    {
        var b = new Breakdown(BreakdownUnit.HeatPerMinute).Base("HeatBase", T.Heat.HeatPerGameMinute);
        HeatMultiplierTerms(b, fleetTech);
        Hooks.TimeHeatTerms(this, b);
        return b;
    }

    /// <summary>The factor of the time heat that the areas add (zone, debt): 1 without any.</summary>
    public float TimeHeatFactor()
    {
        var b = new Breakdown(BreakdownUnit.HeatPerMinute).Base("HeatBase", 1);
        Hooks.TimeHeatTerms(this, b);
        return (float)b.Total;
    }

    void OnFameChanged(object? sender, ValueChangedEventArgs<int> e)
    {
        if (!PressureActive) return;
        int gained = e.NewValue - e.OldValue;
        if (gained <= 0) return;
        AddHeat(HeatModel.FameHeat(T.Heat.HeatPerStandardMission, HeatMultiplier(State.FleetTech), gained, (int)Math.Round(StandardMissionFamePaid(CurrentTier))), Game.Sim);
    }

    /// <summary>
    /// Multiplier of time and fame heat (spec 24, 25) for a fleet tech count: the tech table (spec 26) × the difficulty heat rate (spec 681).
    /// Every heat gain from time or fame and every shown heat rate uses it.
    /// </summary>
    public float HeatMultiplier(int units) => (float)HeatMultiplierTerms(new Breakdown(BreakdownUnit.HeatPerMinute).Base("HeatBase", 1), units).Total;

    /// <summary>Spec 26, 681: the tech table step (with the hint to sell one unit) and area heat multiplier steps (difficulty).</summary>
    Breakdown HeatMultiplierTerms(Breakdown b, int units)
    {
        var table = T.Heat.HeatMultiplierByUnits;
        bool sell = units > 0;
        b.Times("HeatTech", HeatModel.Multiplier(table, units), units.ToString(System.Globalization.CultureInfo.InvariantCulture),
            sell ? "HintSellOne" : null, sell ? HeatModel.Multiplier(table, units - 1) : null);
        Hooks.HeatMultiplierTerms(this, b);
        return b;
    }

    /// <summary>
    /// Fame that a standard mission of the tier pays: the vanilla table value times the same factors as the payout
    /// (difficulty fame factor and RewardScale, see Journey/RewardScale.cs). So "heat per standard mission" holds on every difficulty.
    /// </summary>
    public float StandardMissionFamePaid(int tier) =>
        GameData.StandardMissionFame(tier) * Mode.EconDifficulty.FameRewardFactor * T.Journey.RewardScale;

    /// <summary>
    /// Adds heat and starts any stages it crosses. Call only from simulation logic (or single-player debug keys).
    /// A gain is dropped while Hooks.HeatGainsBlocked is true (spec 921), except with ignoreBlock (debug keys and test commands).
    /// Returns the real change: 0 for a blocked gain, less at the heat limits. Texts that report a change show this (spec 922).
    /// </summary>
    public float AddHeat(float amount, SimRoot sim, bool ignoreBlock = false)
    {
        if (amount > 0 && !ignoreBlock && Hooks.HeatGainsBlocked(this))
        {
            Hooks.RaiseHeatGainBlocked(this, amount);
            return 0f;
        }
        float before = State.Heat;
        State.Heat = HeatModel.Clamp(State.Heat + amount);
        // Spec 19: notoriety sums every real heat gain. It never goes down, so the tech value only ratchets up.
        if (State.Heat > before) State.Notoriety += (State.Heat - before) * Hooks.NotorietyFactor(this);
        int reached = HeatModel.StagesReached(State.Heat, T.Heat.Thresholds());
        while (State.StagesStarted < reached)
        {
            int stage = State.StagesStarted++;
            Log.Info($"stage {stage} ({T.Heat.Stages[stage].Name}) at heat {State.Heat:0.0}");
            Hooks.RaiseStageStarted(this, sim, stage);
        }
        // Heat can drop below thresholds (debug keys). Stages then re-arm.
        if (State.StagesStarted > reached) State.StagesStarted = reached;
        return State.Heat - before;
    }

    /// <summary>Spec 2230: the share of a paid heat cut that works now (recent buys and current heat).</summary>
    public float HeatBuyFactor() => HeatModel.BuyFactor(State.HeatBuys, State.Heat, T.Heat.HeatBuyFalloff, T.Heat.HeatBuyFullHeat);

    /// <summary>Spec 2230: paid heat cuts are on offer now.</summary>
    public bool HeatBuyOpen() => HeatModel.BuyOpen(HeatBuyFactor(), T.Heat.HeatBuyCloseBelow);

    /// <summary>Spec 2230: a paid heat cut happened. Sim logic.</summary>
    public void CountHeatBuy() => State.HeatBuys += 1f;

    /// <summary>Starts the next stage at once, by raising heat to its threshold.</summary>
    public void ForceNextStage(SimRoot sim)
    {
        if (State.StagesStarted >= T.Heat.Stages.Length) { Hooks.RaiseStrikeWave(this, sim); return; }
        AddHeat(Math.Max(0f, T.Heat.Stages[State.StagesStarted].Heat - State.Heat), sim, ignoreBlock: true);
    }

    bool AtStrike => T.Heat.Stages.Length > 0 && State.StagesStarted == T.Heat.Stages.Length && State.Heat >= HeatModel.MaxHeat;

    /// <summary>Game seconds until the next Strike wave, or null while the run is not at full heat in the last stage.</summary>
    public double? SecondsToStrikeWave => AtStrike ? Math.Max(0, T.Hunters.StrikeWaveIntervalSeconds - State.SecondsSinceStrikeWave) : null;

    void TickStrikeWaves(SimRoot sim, double dt)
    {
        if (!AtStrike) { State.SecondsSinceStrikeWave = 0; return; }
        State.SecondsSinceStrikeWave += dt;
        if (State.SecondsSinceStrikeWave < T.Hunters.StrikeWaveIntervalSeconds * Hooks.StrikeWaveIntervalFactor(this)) return;
        State.SecondsSinceStrikeWave = 0;
        Log.Info("strike wave");
        Hooks.RaiseStrikeWave(this, sim);
    }

    internal void BeforeSystemSwitch()
    {
        _nodeBeforeSwitch = Game.CurrentMapNode?.UniqueID;
        // Only a switch to another system archives the old sim first (GameRoot.JumpToNode). A new game or a load has no old sim.
        if (Game.Sim is { } old && Game.SimArchive.ContainsSim(old.MapNode)) Hooks.RaiseSystemLeaving(this, old);
    }

    internal void AfterSystemSwitch()
    {
        ObjectID newNode = Game.CurrentMapNode.UniqueID;
        if (_nodeBeforeSwitch is not { } oldNode || oldNode.Equals(newNode)) return;
        _nodeBeforeSwitch = null;
        State.NodeHeat[oldNode] = State.Heat;
        bool firstVisit = State.VisitedNodes.Add(newNode);
        if (firstVisit) State.SectorIndex++;
        float stored = State.NodeHeat.TryGetValue(newNode, out float h) ? h : 0f;
        float carry = Math.Clamp(Hooks.JumpHeatKept(this), 0f, 1f);
        State.Heat = HeatModel.OnEnterSystem(State.Heat, stored, carry);
        // Stages below the entry heat do not fire again on arrival. This gives the players a moment after each jump.
        State.StagesStarted = HeatModel.StagesReached(State.Heat, T.Heat.Thresholds());
        State.SecondsSinceStrikeWave = 0;
        Log.Info($"entered system {Game.CurrentMapNode.Name}: sector={State.SectorIndex} first={firstVisit} heat={State.Heat:0.0}");
        Hooks.RaiseSystemEntered(this, firstVisit);
    }

    /// <summary>
    /// Spec 474: event, chain and callback pages open only while the run runs and a human ship with crew is in this system. Without
    /// crew the vanilla game-over screen shows (CareerGameModeManager.Update), and a page over it locked the players out.
    /// Limit: ships that wait in another system do not count, so no page opens until a recall. Revisit if a page must reach them.
    /// </summary>
    public bool PagesAllowed(SimRoot sim) =>
        State.Result == RunResult.Running && sim.Ships.HumanPlayerShips.Any(s => s.Crew.Assigned.Count > 0);

    /// <summary>Ends the run as lost. Deterministic callers only (sim logic).</summary>
    public void Lose(string reason)
    {
        if (State.Result != RunResult.Running) return;
        if (Dev.Autotest.GodMode) { Log.Info($"run loss blocked by autotest godmode: {reason}"); return; }
        State.Result = RunResult.Lost;
        State.EndReason = reason;
        Hooks.SetScore(this);
        Log.Info($"run lost: {reason}, score {State.Score}");
        Hooks.RaiseRunEnded(this);
    }

    /// <summary>Ends the run as won. Heat stops; the career can continue.</summary>
    public void Win(string reason)
    {
        if (State.Result != RunResult.Running) return;
        State.Result = RunResult.Won;
        State.HeatEnabled = false;
        State.EndReason = reason;
        Hooks.SetScore(this);
        Log.Info($"run won: {reason}, score {State.Score}");
        Hooks.RaiseRunEnded(this);
    }

    /// <summary>
    /// Runs a GUI action on the main thread at the end of the next frame. Use it for GUI work from hooks that can run while
    /// a game is built: a multiplayer launch, resync or load builds the game on a worker thread.
    /// </summary>
    public static void OnNextFrame(Action action)
    {
        EventHandler<EventArgs>? handler = null;
        handler = (_, _) =>
        {
            Halfling.App.Director.FrameEnded -= handler;
            Errors.Guard("next frame action", action);
        };
        Halfling.App.Director.FrameEnded += handler;
    }

    /// <summary>Replaces the tunables of the run. Deterministic callers only: single-player reload or the host's MP input.</summary>
    internal void ApplyTunables(TunablesFile.Loaded file)
    {
        // Single player applies a changed file or a menu edit from a frame. In co-op only the host's MP input may call this,
        // so there the sim phase check (spec 1009) stays on.
        using SimPhase.Scope? phase = IsMultiplayer ? null : SimPhase.Open("single-player tunables");
        State.Tunables = file.Values;
        State.TunablesHash = file.Hash;
        // New stage thresholds re-baseline like a system entry: stages at or below the current heat count as started and
        // spawn nothing, higher stages wait for heat. This keeps StagesStarted inside a shorter Heat.Stages table too.
        int reached = HeatModel.StagesReached(State.Heat, T.Heat.Thresholds());
        if (reached != State.StagesStarted) Log.Info($"tunables: stages started {State.StagesStarted} -> {reached} for the new thresholds");
        State.StagesStarted = reached;
        Log.Info($"tunables in effect: {file.Hash}");
        Hooks.RaiseTunablesApplied(this);
    }

    /// <summary>
    /// The file changed (spec 52, 60): single player applies it at once, the multiplayer host sends it to every machine.
    /// Clients ignore their file. A bad file keeps the values in effect (spec 53). The same values as the latest ones do nothing.
    /// </summary>
    internal void ReloadTunables()
    {
        if (IsMultiplayer && !Game.NetManager.IsHost) return;
        if (TunablesFile.Read() is not { } file || file.Hash == LatestTunables.Hash) return;
        if (IsMultiplayer) TunablesInput.Send(this, file);
        else ApplyTunables(file);
        Game.Gui.ShowAreaName("Hot Cargo tunables reloaded");
    }
}
