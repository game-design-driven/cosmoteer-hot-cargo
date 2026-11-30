using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Factions;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Stasis;
using Halfling.Events;
using Halfling.Serialization;
using HarmonyLib;
using HotCargo.Contracts;
using HotCargo.Core;
using HotCargo.Hunters;
using HotCargo.Journey;
using HotCargo.RunModes;
using HotCargo.Tech;

namespace HotCargo.Telemetry;

/// <summary>Telemetry data that the career save keeps (path HotCargoTelemetry), so a loaded game continues the same run ID.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class TelemetrySaveData
{
    [Serialize] public string RunId = "";
    [Serialize(Optional = true)] public int Sessions;
    /// <summary>Spec 1589: run game seconds of each accept, by mission ID, so mission.ended has its duration after a load.</summary>
    [Serialize(Optional = true)] public Dictionary<string, double> Accepted = new();
}

/// <summary>
/// One telemetry session: one game from its start or load until it closes. It writes one JSONL file (TELEMETRY.md).
/// It reads game state from the sim tick, game events and the patches in TelemetryPatches. It never changes game state,
/// so co-op machines can differ in telemetry settings without a desync.
/// </summary>
sealed class Session
{
    public static Session? Current { get; private set; }

    /// <summary>Set by the load constructor patch, read by the next Start.</summary>
    internal static TelemetrySaveData? PendingLoaded;

    /// <summary>Set by Run.Hooks.NewRunStarted, which runs inside Run.Start before the session starts.</summary>
    internal static bool NewRunPending;

    public Run Run { get; }
    public GameRoot Game { get; }
    public string RunId { get; }
    public string SessionId { get; }
    public int SessionNumber { get; }
    public string FilePath { get; }
    /// <summary>The file that gets new lines now: the newest part of the session.</summary>
    public string WriterPath => TelemetryWriter.CurrentPath ?? FilePath;
    readonly Stopwatch _real = Stopwatch.StartNew();
    public double RealSeconds => _real.Elapsed.TotalSeconds;
    public double SimSeconds => _simSeconds;
    TelemetryTunables T => Run.T.Telemetry;
    TelemetryTunables? _maskFrom;

    // ---- Context, cached so that events from any thread read only plain fields.
    string _system = "", _arch = "";
    int _tier;
    /// <summary>Sim seconds of this session, summed from ticks. Unlike RunState.GameSeconds it keeps counting after a win.</summary>
    double _simSeconds;

    // ---- Change detection
    RunResult _result;
    int _fleetTech = -1, _players;
    int _pendingSerial, _resultSerial;
    readonly Dictionary<ObjectID, (string Chain, string Stage, string Pending)> _chains = [];
    long _techValue = -1;
    double _nextSecond, _nextAccrual, _nextScan, _nextSnapshot;
    readonly Dictionary<int, int> _money = [];

    // ---- System visit
    double _enteredSim, _enteredReal;
    /// <summary>Set at system entry. The first tick with player ships in the new system takes a snapshot.</summary>
    bool _snapAfterEntry;
    int _missionsDoneInSystem, _missionsAcceptedInSystem;
    float _heatBeforeJump, _jumpHeatKept = 1f;
    string _jumpKind = "";

    // ---- Heat accrual of continuous sources and hints for tech count changes
    readonly Dictionary<string, double> _heatAccrual = [];
    readonly List<(string Cause, double At)> _techHints = [];

    // ---- Fights (spec 1588) and the loss timer state (spec 1590)
    FightJoiner? _fights;

    // ---- Time use of the stay (spec 1760 to 1763): sampled every UseSampleSeconds of sim time, the sample's activity takes the time since the last one.
    const double UseSampleSeconds = 0.5;
    readonly TimeUse _stayUse = new(), _sessionUse = new();
    readonly Lock _useGate = new();
    double _lastUseSample;
    /// <summary>Spec 2010: the activity of the newest sample; the real time of a frame in play goes to it.</summary>
    Activity _lastActivity = Activity.Idle;
    /// <summary>Spec 2010, 2013: real seconds by place and the design work, of the stay and of the session. Under _useGate.</summary>
    readonly RealTimeUse _stayReal = new(), _sessionReal = new();
    readonly DesignCount _stayDesign = new(), _sessionDesign = new();
    /// <summary>Spec 2014: per ship, the real time of the first edit since its last apply and the edits since then.</summary>
    readonly Dictionary<ObjectID, DesignIteration> _designIteration = [];
    readonly record struct DesignIteration(double FirstEditReal, int Edits, int Parts);
    readonly Lock _fightGate = new();
    string _lossTimer = "";

    // ---- Missions
    readonly HashSet<ObjectID> _offersSeen = [];
    /// <summary>Run game seconds of each accept by mission ID. The save keeps them (spec 1589).</summary>
    readonly Dictionary<string, double> _accepted = [];
    /// <summary>Spec 1991: the objective states of each open mission at the last check, to see an objective change.</summary>
    readonly Dictionary<ObjectID, string> _objectiveStates = [];
    internal Dictionary<string, double> AcceptedCopy() { lock (_accepted) return new(_accepted); }
    MissionManager? _log;

    // ---- Ships
    SimRoot? _hookedSim;
    readonly Dictionary<ObjectID, HashSet<ObjectID>> _shipsSeen = [];
    HashSet<ObjectID> _seenHere = [];

    Session(Run run, string runId, int number)
    {
        Run = run;
        Game = run.Game;
        RunId = runId;
        SessionNumber = number;
        SessionId = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId % 100000}";
        FilePath = "";
        RefreshPlace();
        _result = run.State.Result;
        _pendingSerial = run.State.Events.Pending?.Serial ?? 0;
        _resultSerial = run.State.Events.LastResult?.Serial ?? 0;
        foreach (int p in Game.HumanPlayersIndexes) _money[p] = Game.GetPlayerState(p, deterministic: true).Money;
        _players = _money.Count;
        _heatBeforeJump = run.State.Heat;
        string name = $"{RunId}__{SessionId}";
        string folder = Path.Combine(Mod.ModRoot, "telemetry");
        var t = run.T.Telemetry;
        string partHeader = Tele.Json(w =>
        {
            w.WriteStartObject();
            w.WriteString("e", "file.part");
            w.WriteNumber("part", 0);
            w.WriteString("run", RunId);
            w.WriteString("session", SessionId);
            w.WriteEndObject();
        });
        FilePath = TelemetryWriter.Open(folder, name, t.MaxFileMegabytes, t.MaxFolderMegabytes, partHeader).FilePath;
    }

    // ---- Lifecycle

    internal static void Start(CareerGameModeManager mode, bool loaded)
    {
        End("replaced");
        var saved = PendingLoaded;
        PendingLoaded = null;
        bool newRun = NewRunPending;
        NewRunPending = false;
        if (Run.Current is not { } run || run.Mode != mode) return;
        if (!run.T.Telemetry.Enabled) { Tele.SetMask(null); return; }
        string runId = !newRun && saved is { RunId.Length: > 0 } ? saved.RunId : $"r{DateTime.Now:yyyyMMdd-HHmmss}-{Random.Shared.Next(0x10000):x4}";
        string folder = Path.Combine(Mod.ModRoot, "telemetry");
        string[] files = Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder).Select(f => Path.GetFileName(f))] : [];
        int number = TelemetryModel.SessionNumber(newRun ? 0 : saved?.Sessions ?? 0, files, runId);
        var s = new Session(run, runId, number);
        if (saved is not null && !newRun) foreach (var (id, at) in saved.Accepted) s._accepted[id] = at;
        Current = s;
        Stats.Reset();
        Perf.ResetSession();
        TelemetryArea.OnSessionStarted(run);
        s.SyncMask();
        s.Subscribe();
        s.WriteHeader(loaded, newRun, idFromSave: !newRun && saved is { RunId.Length: > 0 });
        if (newRun) Tele.Emit(Cat.Run, "run.new", w => w.WriteNumber("starting_tech", run.T.Tech.StartingTechUnits));
        else Tele.Emit(Cat.Run, "run.loaded", w => { w.WriteString("result", run.State.Result.ToString()); w.WriteNumber("sessions", s.SessionNumber); });
        // In co-op a load of a running game is a resync (after a desync) or a join; the game built a new game from the host's state.
        if (loaded && run.IsMultiplayer) Tele.Emit(Cat.Coop, "mp.game_loaded", w => { w.WriteBoolean("host", run.Game.NetManager.IsHost); w.WriteNumber("players", run.Game.HumanPlayersIndexes.Count()); });
        if (loaded && run.IsMultiplayer) FleetTelemetry.AfterResync(s);
        // Spec 1585: the file name only. The folder holds the user folder and the Steam ID.
        Log.Info($"telemetry: session {s.SessionId} (number {s.SessionNumber}) of run {s.RunId} writes {Path.GetFileName(s.FilePath)}");
    }

    static readonly Lock EndGate = new();

    internal static void End(string reason)
    {
        lock (EndGate) EndLocked(reason);
    }

    static void EndLocked(string reason)
    {
        if (Current is not { } s) return;
        s.CloseFight();
        Tele.Emit(Cat.Run, "session.end", w =>
        {
            w.WriteString("reason", reason);
            w.WriteString("result", s.Run.State.Result.ToString());
            Tele.Num(w, "real_s", s.RealSeconds);
            Tele.Num(w, "sim_s", s._simSeconds);
            w.WriteNumber("events", Interlocked.Read(ref Stats.Events) + 1);
            w.WriteNumber("dropped", Interlocked.Read(ref Stats.Dropped));
            Tele.Num(w, "overhead_ms", Stats.Ms(Interlocked.Read(ref Stats.OverheadTicks)));
            Tele.Num(w, "writer_ms", Stats.Ms(Interlocked.Read(ref Stats.WriterTicks)));
            w.WriteNumber("frames", Perf.SessionFrames);
            Tele.Num(w, "frame_ms", Perf.SessionFrameMs);
            lock (s._useGate)
            {
                s._sessionReal.Write(w);
                s._sessionDesign.Write(w);
            }
            w.WriteNumber("ticks", Perf.SessionTicks);
            Tele.Num(w, "tick_ms", Perf.SessionTickMs);
            Tele.Num(w, "overhead_pct_wall", Stats.Ms(Interlocked.Read(ref Stats.OverheadTicks)) * 100 / (s.RealSeconds * 1000));
            w.WriteNumber("trace_missing", Stats.TraceMissing);
        });
        s.Unsubscribe();
        Current = null;
        Tele.SetMask(null);
        TelemetryWriter.Close();
        // Spec 1593, 1997: a co-op client whose game closes or crashes sends the rest of its files once.
        if (reason is "game_closed" or "game_closed_after_loss" or "crash")
        {
            Errors.Guard("telemetry relay rest", () => Relay.SendRest(s));
            Relay.ReportUnsent();
        }
    }

    // Telemetry is local: its handlers never rest (Errors.Guard), so the run state stays the same on every co-op machine.
    EventHandler<SimRoot>? _tick;
    EventHandler<ValueChangedEventArgs<int>>? _fameChanged;
    EventHandler<FactionReputationChangedEventArgs>? _reputationChanged;
    EventHandler<Cosmoteer.Simulation.Doodads.POIDoodad>? _poiDiscovered;
    EventHandler<PlayerState>? _moneyChanged;
    EventHandler<ResourceTradeEventArgs>? _tradeDelivery;
    EventHandler<ResourceTradeEventArgs>? _tradePickup;
    EventHandler<Mission>? _missionAdded;
    EventHandler<Mission>? _missionRemoved;
    EventHandler<Ship>? _shipAdded;
    EventHandler<Cosmoteer.Crew.CrewDeathArgs>? _crewKilled;

    void Subscribe()
    {
        Game.EventHub.Tick += _tick ??= Errors.Guarded<SimRoot>("telemetry tick", OnTick, local: true);
        Game.EventHub.PlayerFameChanged += _fameChanged ??= Errors.Guarded<ValueChangedEventArgs<int>>("telemetry fame", OnFameChanged, local: true);
        Game.EventHub.FactionReputationChanged += _reputationChanged ??= Errors.Guarded<FactionReputationChangedEventArgs>("telemetry reputation", OnReputationChanged, local: true);
        Game.EventHub.POIDiscovered += _poiDiscovered ??= Errors.Guarded<Cosmoteer.Simulation.Doodads.POIDoodad>("telemetry poi", OnPoiDiscovered, local: true);
        Game.EventHub.PlayerMoneyChanged += _moneyChanged ??= Errors.Guarded<PlayerState>("telemetry money", TelemetryPatches.OnMoneyChanged, local: true);
        Game.EventHub.ResourceTradeDelivery += _tradeDelivery ??= Errors.Guarded<ResourceTradeEventArgs>("telemetry trade delivery", TelemetryPatches.OnTradeDelivery, local: true);
        Game.EventHub.ResourceTradePickup += _tradePickup ??= Errors.Guarded<ResourceTradeEventArgs>("telemetry trade pickup", TelemetryPatches.OnTradePickup, local: true);
        Game.Popping += OnPopping;
        _log = Run.Mode.Missions;
        _log.MissionAdded += _missionAdded ??= Errors.Guarded<Mission>("telemetry mission added", OnMissionAdded, local: true);
        _log.MissionRemoved += _missionRemoved ??= Errors.Guarded<Mission>("telemetry mission removed", OnMissionRemoved, local: true);
    }

    void Unsubscribe()
    {
        Game.EventHub.Tick -= _tick;
        Game.EventHub.PlayerFameChanged -= _fameChanged;
        Game.EventHub.FactionReputationChanged -= _reputationChanged;
        Game.EventHub.POIDiscovered -= _poiDiscovered;
        Game.EventHub.PlayerMoneyChanged -= _moneyChanged;
        Game.EventHub.ResourceTradeDelivery -= _tradeDelivery;
        Game.EventHub.ResourceTradePickup -= _tradePickup;
        Game.Popping -= OnPopping;
        if (_log is not null) { _log.MissionAdded -= _missionAdded; _log.MissionRemoved -= _missionRemoved; }
        if (_hookedSim is not null) { _hookedSim.Ships.Added -= _shipAdded; _hookedSim.Crew.CrewKilled -= _crewKilled; }
    }

    void OnPopping(object? sender, EventArgs e) => End(Run.State.Result == RunResult.Lost ? "game_closed_after_loss" : "game_closed");

    void SyncMask()
    {
        if (ReferenceEquals(_maskFrom, T)) return;
        _maskFrom = T;
        Tele.SetMask(T);
    }

    void RefreshPlace()
    {
        _system = Game.CurrentMapNode?.Name ?? "";
        _arch = Run.Mode.CurrentSectorType?.ID.ToString() ?? "";
        _tier = Run.CurrentTier;
    }

    /// <summary>The common fields of every event (TELEMETRY.md). Reads plain fields only, so it cannot throw.</summary>
    public void WriteContext(Utf8JsonWriter w)
    {
        var s = Run.State;
        Tele.Num(w, "gs", s.GameSeconds);
        Tele.Num(w, "ss", _simSeconds);
        w.WriteNumber("sec", s.SectorIndex);
        w.WriteString("sys", _system);
        w.WriteNumber("tier", _tier);
        w.WriteString("arch", _arch);
        Tele.Num(w, "heat", s.Heat);
        w.WriteNumber("tech", s.FleetTech);
    }

    void WriteHeader(bool loaded, bool newRun, bool idFromSave)
    {
        var mode = Run.Mode;
        var t = Run.T;
        string tunables = Tele.Json(w => Reflect.WriteObject(w, t));
        string fullHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tunables)))[..8];
        var init = mode.Init as CareerInit;
        Tele.Emit(Cat.Run, "session.start", w =>
        {
            w.WriteNumber("schema", 1);
            w.WriteString("run", RunId);
            w.WriteString("session", SessionId);
            w.WriteNumber("session_no", SessionNumber);
            w.WriteBoolean("new_run", newRun);
            w.WriteBoolean("loaded", loaded);
            w.WriteBoolean("run_id_from_save", idFromSave);
            w.WriteString("wall_utc", DateTime.UtcNow.ToString("O"));
            w.WriteString("game_version", GameVersion());
            w.WriteString("mod_version", ModVersion());
            w.WriteString("tunables_hash", Run.State.TunablesHash);
            w.WriteString("tunables_full_hash", fullHash);
            if (init is not null)
            {
                w.WriteString("seed", init.RandSeed.ToString());
                w.WriteNumber("map_size_index", init.MapSizeIndex);
                var sizes = GameApp.Rules.CareerMode.MapSizes;
                if (init.MapSizeIndex >= 0 && init.MapSizeIndex < sizes.Length) w.WriteString("map", sizes[init.MapSizeIndex].NameKey.Key);
            }
            w.WriteNumber("map_nodes", Run.State.VisitedNodes.Count);
            w.WriteString("combat_difficulty", mode.CombatDifficulty.ID.ToString());
            w.WriteString("econ_difficulty", mode.EconDifficulty.ID.ToString());
            w.WriteString("crew_scarcity", mode.CrewScarcity.ID.ToString());
            w.WriteBoolean("ironman", mode.IsIronmanModeEnabled);
            // Run modes (SPEC section 34): the Hot Cargo pressure that the three difficulty levels give.
            var pressure = Run.Pressure();
            w.WriteStartObject("pressure");
            Tele.Num(w, "heat_rate", pressure.HeatRate);
            Tele.Num(w, "hunter_ships", pressure.HunterShips);
            w.WriteNumber("hunter_tiers", pressure.HunterTiers);
            Tele.Num(w, "contract_fees", pressure.ContractFees);
            Tele.Num(w, "tech_value", pressure.TechValue);
            w.WriteEndObject();
            Tele.Num(w, "money_reward_factor", mode.EconDifficulty.MoneyRewardFactor);
            Tele.Num(w, "fame_reward_factor", mode.EconDifficulty.FameRewardFactor);
            w.WriteNumber("players", Game.HumanPlayersIndexes.Count());
            Tele.Num(w, "enemy_scale_setting", Scaling.EnemyScale.Setting(Game));
            Tele.Num(w, "enemy_scale_factor", Scaling.EnemyScale.Factor(Game.Sim));
            w.WriteNumber("local_player", Game.LocalPlayerIndex);
            w.WriteBoolean("mp", Run.IsMultiplayer);
            w.WriteBoolean("host", !Run.IsMultiplayer || Game.NetManager.IsHost);
            w.WriteBoolean("autotest", Dev.Autotest.IsActive);
            w.WriteString("label", TelemetryArea.Label);
            w.WriteNumber("cores", Environment.ProcessorCount);
            w.WriteString("os", Environment.OSVersion.VersionString);
            w.WritePropertyName("tunables");
            w.WriteRawValue(tunables, skipInputValidation: true);
        });
        // Spec 2674: the mission content that this session loaded, one row for each mod.
        Tele.Emit(Cat.Run, "content.loaded", w =>
        {
            w.WriteString("hash", Content.ContentRuntime.Hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture));
            w.WriteStartArray("mods");
            foreach (var m in Content.ContentRuntime.Loads)
            {
                w.WriteStartObject();
                w.WriteString("mod", m.Mod);
                w.WriteNumber("files", m.Files);
                w.WriteNumber("compile_ms", m.CompileMs);
                w.WriteBoolean("cached", m.Cached);
                w.WriteNumber("missions", m.Missions);
                w.WriteNumber("warnings", m.Warnings);
                w.WriteNumber("errors", m.Errors);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        });
    }

    static string GameVersion() =>
        typeof(GameApp).Assembly.GetType("Cosmoteer.Versions")?.GetField("GameVersionBuild")?.GetValue(null) as string ?? "unknown";

    /// <summary>
    /// The assembly version with the git commit that the SDK adds at build time ("1.0.0+&lt;sha&gt;").
    /// Limit: it names the HEAD commit and does not show uncommitted changes. Revisit if test builds from dirty trees need telling apart.
    /// </summary>
    static string ModVersion() =>
        typeof(Session).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    // ---- Sim tick

    void OnTick(object? sender, SimRoot sim)
    {
        if (sim != Game.Sim || Current != this) return;
        long t0 = Stats.Enter();
        try { Tick(sim); }
        catch (Exception ex) { Errors.Report("telemetry tick", ex.Message, ex); }
        finally { Stats.Exit(t0); }
    }

    void Tick(SimRoot sim)
    {
        SyncMask();
        _simSeconds += sim.FixedUpdater.Interval.Seconds;
        var state = Run.State;
        if (sim != _hookedSim) HookSim(sim);
        if (state.Result != _result)
        {
            _result = state.Result;
            string what = _result switch { RunResult.Won => "run.won", RunResult.Lost => "run.lost", _ => "run.result" };
            Tele.Emit(Cat.Run, what, w =>
            {
                w.WriteString("reason", state.EndReason);
                w.WriteNumber("score", state.Score);
                w.WriteNumber("delivered", state.DeliveredUnits);
                Tele.Num(w, "notoriety", state.Notoriety);
                w.WriteNumber("peak_tier", state.PeakTier);
                WriteMoney(w);
            });
            Snapshot(sim, "result");
        }
        if (state.FleetTech != _fleetTech)
        {
            int before = _fleetTech;
            _fleetTech = state.FleetTech;
            TechChanged(before, _fleetTech);
        }
        if (_simSeconds >= _nextSecond)
        {
            _nextSecond = _simSeconds + 1;
            EverySecond(sim);
        }
        if (_simSeconds >= _nextAccrual)
        {
            _nextAccrual = _simSeconds + T.AccrualSeconds;
            FlushAccrual();
        }
        if (_simSeconds >= _nextScan)
        {
            _nextScan = _simSeconds + T.ScanSeconds;
            ScanOffers(sim);
            ScanStasis(sim);
        }
        if (_simSeconds - _lastUseSample >= UseSampleSeconds) SampleUse(sim);
        if (_snapAfterEntry && sim.Ships.HumanPlayerShips.Any())
        {
            _snapAfterEntry = false;
            Snapshot(sim, "entry");
        }
        if (_simSeconds >= _nextSnapshot)
        {
            _nextSnapshot = _simSeconds + T.SnapshotSeconds;
            Snapshot(sim, "timer");
        }
    }

    void EverySecond(SimRoot sim)
    {
        _tier = Run.CurrentTier;
        long value = TechPrice.Sell(Run);
        if (value != _techValue)
        {
            long before = _techValue;
            _techValue = value;
            Tele.Emit(Cat.Tech, "tech.value", w =>
            {
                w.WriteNumber("from", before);
                w.WriteNumber("to", value);
                w.WriteNumber("buyer_unit", Buyer.UnitPrice(Run));
                w.WriteNumber("buyback", TechPrice.Buy(Run));
                Tele.Num(w, "notoriety", Run.State.Notoriety);
                w.WriteNumber("peak_tier", Run.State.PeakTier);
            });
        }
        // Money that changed without PlayerState.AddMoney (direct sets: tech unlocks, career start).
        foreach (int p in Game.HumanPlayersIndexes)
        {
            int now = Game.GetPlayerState(p, deterministic: true).Money;
            int known;
            lock (_money) { if (!_money.TryGetValue(p, out known)) known = now; _money[p] = now; }
            if (known != now)
            {
                Tele.Emit(Cat.Economy, "econ.money", w =>
                {
                    w.WriteNumber("player", p);
                    w.WriteNumber("amount", now - known);
                    w.WriteNumber("after", now);
                    w.WriteString("src", "untracked");
                });
            }
        }
        StoryDiff();
        if (Tele.On(Cat.Missions)) ObjectiveChanges(sim);
        if (Tele.On(Cat.Tech)) LossTimerState(sim);
        if (Tele.On(Cat.Combat)) { TickFight(); FleetTelemetry.RememberFleet(this, sim); }
        int players = Game.HumanPlayersIndexes.Count();
        if (players != _players)
        {
            int before = _players;
            _players = players;
            if (before > 0) Tele.Emit(Cat.Coop, "mp.players", w => { w.WriteNumber("from", before); w.WriteNumber("to", players); });
        }
    }

    // ---- Heat

    /// <summary>Called by the AddHeat patch. Continuous sources (time, trail) are summed; every other change is its own event.</summary>
    internal void HeatChanged(string src, string? caller, float requested, float before, float after)
    {
        if (src is "time" or "trail")
        {
            lock (_heatAccrual) _heatAccrual[src] = _heatAccrual.GetValueOrDefault(src) + (after - before);
            return;
        }
        string ctx = Tele.Path;
        Tele.Emit(Cat.Heat, "heat.change", w =>
        {
            w.WriteString("src", src);
            if (caller is not null) w.WriteString("caller", caller);
            if (ctx.Length > 0) w.WriteString("ctx", ctx);
            Tele.Num(w, "amount", requested);
            Tele.Num(w, "delta", after - before);
            Tele.Num(w, "before", before);
            Tele.Num(w, "after", after);
            w.WriteNumber("stages", Run.State.StagesStarted);
        });
    }

    void FlushAccrual()
    {
        KeyValuePair<string, double>[] sums;
        lock (_heatAccrual)
        {
            sums = [.. _heatAccrual];
            _heatAccrual.Clear();
        }
        if (sums.Length > 0 && sums.Any(kv => kv.Value != 0))
        {
            Tele.Emit(Cat.Heat, "heat.accrual", w =>
            {
                Tele.Num(w, "window_s", T.AccrualSeconds);
                foreach (var (src, sum) in sums) Tele.Num(w, src, sum);
                Tele.Num(w, "mult", Run.HeatMultiplier(Run.State.FleetTech));
                Tele.Num(w, "time_per_min", Run.TimeHeatPerMinute(Run.State.FleetTech));
                Tele.Num(w, "trail_per_min", ContractBook.TrailPerMinute(Run, ContractBook.OpenWeight(Run)));
            });
        }
        TelemetryPatches.FlushDamage();
    }

    internal static void OnStageStarted(Run run, SimRoot sim, int stage)
    {
        if (Current?.Run != run) return;
        Tele.Emit(Cat.Heat, "heat.stage", w =>
        {
            w.WriteNumber("stage", stage);
            w.WriteString("name", stage < run.T.Heat.Stages.Length ? run.T.Heat.Stages[stage].Name : "?");
            w.WriteNumber("live_hunters", HunterSpawner.Hunters(sim).Count());
            Tele.Num(w, "since_entry_s", Current._simSeconds - Current._enteredSim);
        });
    }

    internal static void OnStrikeWave(Run run, SimRoot sim)
    {
        if (Current?.Run != run) return;
        Tele.Emit(Cat.Heat, "heat.strike_wave", w => w.WriteNumber("live_hunters", HunterSpawner.Hunters(sim).Count()));
    }

    // ---- Fights (spec 1588): damage windows and wrecks joined into one event per fight. Wrecks can come from worker threads.

    FightJoiner Fights => _fights ??= new FightJoiner(T.FightGapSeconds);

    internal void FightWindow(IReadOnlyDictionary<string, long> damage)
    {
        Fight? ended;
        lock (_fightGate) ended = Fights.AddWindow(Run.State.GameSeconds, T.AccrualSeconds, Run.State.SectorIndex, damage);
        EmitFight(ended);
    }

    internal void FightDestroyed(string side)
    {
        Fight? ended;
        lock (_fightGate) ended = Fights.AddDestroyed(Run.State.GameSeconds, Run.State.SectorIndex, side);
        EmitFight(ended);
    }

    internal void FightCrewDied() { lock (_fightGate) Fights.AddCrewDeath(); }

    /// <summary>Spec 1761: a combat.fight is open and its last damage window is at most AccrualSeconds old.</summary>
    internal bool InFight
    {
        get { lock (_fightGate) return Fights.Current is { } f && Run.State.GameSeconds - f.End <= T.AccrualSeconds; }
    }

    /// <summary>Gives the sim seconds since the last sample to the activity that the signals show now.</summary>
    void SampleUse(SimRoot sim) => AddUse(ActivitySignalsReader.Read(this, sim));

    void AddUse(ActivitySignals signals)
    {
        double dt = _simSeconds - _lastUseSample;
        _lastUseSample = _simSeconds;
        lock (_useGate) { _stayUse.Add(signals, dt); _sessionUse.Add(signals, dt); _lastActivity = TimeUse.Pick(signals); }
    }

    /// <summary>Spec 2010: a frame of real time, at the place that this machine's screen shows. Main thread (Perf).</summary>
    internal RealUse AddReal(ScreenState screen, double seconds)
    {
        lock (_useGate)
        {
            var place = RealTimeUse.Pick(screen, _lastActivity);
            _stayReal.Add(place, seconds);
            _sessionReal.Add(place, seconds);
            return place;
        }
    }

    internal double SessionReal(RealUse place) { lock (_useGate) return _sessionReal[place]; }
    internal int SessionApplies { get { lock (_useGate) return _sessionDesign.Applies; } }

    /// <summary>
    /// Spec 2013, 2014: a ship update input of any player ran in the sim. Edits and live edits only count; an apply also writes a
    /// "design.apply" event with the size of the change and the edits since the last apply of that ship.
    /// </summary>
    internal void OnDesign(DesignChange change, Ship ship, int playerIndex, int added, int removed)
    {
        double now = RealSeconds;
        DesignIteration iteration;
        lock (_useGate)
        {
            _stayDesign.Add(change, added + removed);
            _sessionDesign.Add(change, added + removed);
            if (change == DesignChange.Live) return;
            if (change == DesignChange.Edit)
            {
                var it = _designIteration.GetValueOrDefault(ship.UniqueID, new DesignIteration(now, 0, 0));
                _designIteration[ship.UniqueID] = it with { Edits = it.Edits + 1, Parts = it.Parts + added + removed };
                return;
            }
            // An apply without edits since the last one (a rebuild, a resume): its iteration time is 0.
            if (!_designIteration.Remove(ship.UniqueID, out iteration)) iteration = new DesignIteration(now, 0, 0);
        }
        Tele.Emit(Cat.Run, "design.apply", w =>
        {
            w.WriteString("ship", ship.UniqueID.ToString());
            w.WriteString("name", ship.Metadata.PlainShipName);
            w.WriteNumber("player", playerIndex);
            w.WriteNumber("parts_added", added);
            w.WriteNumber("parts_removed", removed);
            w.WriteNumber("edits", iteration.Edits);
            w.WriteNumber("blueprint_parts", iteration.Parts);
            Tele.Num(w, "iteration_real_s", now - iteration.FirstEditReal);
        });
    }

    internal double SessionUse(Activity a) { lock (_useGate) return _sessionUse[a]; }

    void WriteUse(Utf8JsonWriter w, string prefix = "")
    {
        lock (_useGate)
        {
            _stayUse.Write(w, prefix);
            _stayReal.Write(w, prefix);
            _stayDesign.Write(w, prefix);
        }
    }

    void CloseFight()
    {
        Fight? ended;
        lock (_fightGate) ended = Fights.Close();
        EmitFight(ended);
    }

    void TickFight()
    {
        Fight? ended;
        lock (_fightGate) ended = Fights.Tick(Run.State.GameSeconds, Run.State.SectorIndex);
        EmitFight(ended);
    }

    static void EmitFight(Fight? f)
    {
        if (f is not null) Tele.Emit(Cat.Combat, "combat.fight", f, static (w, x) => TelemetryModel.WriteFight(w, x));
    }

    // ---- Loss timer (spec 1590): running, paused with the reason, or idle. Emitted when the state changes.

    void LossTimerState(SimRoot sim)
    {
        var s = Run.State;
        string? pause = s.FleetTech == 0 ? LossTimer.PauseReason(Run, sim) : null;
        string state = pause is not null ? "paused" : LossTimer.IsRunning(Run) ? "running" : "idle";
        string key = state + pause;
        if (key == _lossTimer) return;
        _lossTimer = key;
        Tele.Emit(Cat.Tech, "tech.loss_timer", w =>
        {
            w.WriteString("state", state);
            if (pause is not null) w.WriteString("reason", pause);
            w.WriteBoolean("timer_running", LossTimer.IsRunning(Run));
            Tele.Num(w, "elapsed_s", s.SecondsWithoutTech);
            if (LossTimer.SecondsLeft(Run) is { } left) Tele.Num(w, "left_s", left);
        });
    }

    // ---- Jumps and systems

    internal void BeforeSwitch()
    {
        _heatBeforeJump = Run.State.Heat;
        // Factions (jump heat cuts): the kind of this jump and the share of heat it keeps. Read now, before the Factions area clears them.
        _jumpKind = Factions.Jumps.PendingKind(Run).ToString();
        _jumpHeatKept = Run.Hooks.JumpHeatKept(Run);
        // The ships are in jump limbo now, so the fleet tech count drops to 0 until they arrive.
        AddTechHint("jump");
        if (Game.Sim is { } stay) SampleUse(stay);
        CloseFight();
        // Spec 1582: the ships in jump limbo jump; the human ships still in the old system stay behind.
        var path = FleetTelemetry.JumpPath(Game);
        var jumped = Game.ShipsInJumpLimbo.Where(sh => sh.IsHumanPlayerShip).OrderBy(sh => sh.UniqueID).ToList();
        var left = Game.Sim is { } old ? old.Ships.HumanPlayerSignificantShips.Where(sh => !jumped.Contains(sh)).OrderBy(sh => sh.UniqueID).ToList() : [];
        Tele.Emit(Cat.Run, "run.jump", w =>
        {
            w.WriteString("from", _system);
            if (Game.DestinationMapNode.Confirmed is { } to) w.WriteString("to", to.Name);
            w.WriteString("kind", _jumpKind);
            Tele.Num(w, "heat_kept", _jumpHeatKept);
            Tele.Num(w, "stay_s", _simSeconds - _enteredSim);
            Tele.Num(w, "stay_real_s", RealSeconds - _enteredReal);
            WriteUse(w);
            w.WriteNumber("open_contracts", ContractBook.Open(Run).Count());
            TelemetryModel.WriteJumpShips(w, "jumped", jumped.Select(sh => FleetTelemetry.JumpShipOf(sh, path)));
            TelemetryModel.WriteJumpShips(w, "left", left.Select(sh => FleetTelemetry.JumpShipOf(sh, path)));
        });
        if (Tele.On(Cat.Combat)) FleetTelemetry.EmitLeftBehind(left);
    }

    internal static void OnSystemEntered(Run run, bool firstVisit)
    {
        if (Current is not { } s || s.Run != run) return;
        string from = s._system;
        double staySim = s._simSeconds - s._enteredSim, stayReal = s.RealSeconds - s._enteredReal;
        int done = s._missionsDoneInSystem, accepted = s._missionsAcceptedInSystem;
        // The sim seconds of the jump itself (since the last sample of the old system) count as travel of the old stay.
        s.AddUse(new ActivitySignals(Fight: false, Build: false, Trade: false, Travel: true, Repair: false));
        s.RefreshPlace();
        Tele.Emit(Cat.Run, "system.enter", w =>
        {
            w.WriteString("from", from);
            w.WriteBoolean("first_visit", firstVisit);
            Tele.Num(w, "prev_stay_s", staySim);
            Tele.Num(w, "prev_stay_real_s", stayReal);
            s.WriteUse(w, "prev_");
            w.WriteNumber("prev_missions_done", done);
            w.WriteNumber("prev_missions_accepted", accepted);
            Tele.Num(w, "heat_before", s._heatBeforeJump);
            w.WriteString("jump_kind", s._jumpKind);
            Tele.Num(w, "heat_kept", s._jumpHeatKept);
            w.WriteNumber("stages", run.State.StagesStarted);
            w.WriteNumber("peak_tier", run.State.PeakTier);
            w.WriteNumber("visited", run.State.VisitedNodes.Count);
        });
        s.AddTechHint("jump");
        s._snapAfterEntry = true;
        s._enteredSim = s._simSeconds;
        s._enteredReal = s.RealSeconds;
        lock (s._useGate) { s._stayUse.Reset(); s._stayReal.Reset(); s._stayDesign.Reset(); }
        s._missionsDoneInSystem = s._missionsAcceptedInSystem = 0;
        s._offersSeen.Clear();
        s._nextScan = s._simSeconds + 2;
    }

    // ---- Tech

    internal void AddTechHint(string cause)
    {
        lock (_techHints) _techHints.Add((cause, _simSeconds));
    }

    void TechChanged(int before, int after)
    {
        // Ships enter jump limbo a moment before the system switch, so the count drops before BeforeSwitch gives its hint.
        if (Game.ShipsInJumpLimbo.Count > 0) AddTechHint("jump");
        const double HintSeconds = 5;
        string[] recent;
        lock (_techHints)
        {
            _techHints.RemoveAll(h => _simSeconds - h.At > HintSeconds);
            recent = [.. _techHints.Select(h => h.Cause).Distinct()];
        }
        Tele.Emit(Cat.Tech, "tech.count", w =>
        {
            if (before >= 0) w.WriteNumber("from", before); else w.WriteNull("from");
            w.WriteNumber("to", after);
            w.WriteNumber("delta", before >= 0 ? after - before : 0);
            w.WriteString("cause", before < 0 ? "initial" : recent.Length > 0 ? recent[^1] : "other");
            w.WriteStartArray("hints");
            foreach (string h in recent) w.WriteStringValue(h);
            w.WriteEndArray();
        });
    }

    // ---- Events and chains: diffs of the saved state, so every page, result and stage change shows whatever code caused it.

    void StoryDiff()
    {
        if (!Tele.On(Cat.Story)) return;
        var ev = Run.State.Events;
        if (ev.Pending is { } p && p.Serial != _pendingSerial)
        {
            _pendingSerial = p.Serial;
            Tele.Emit(Cat.Story, "event.shown", w =>
            {
                w.WriteString("event", p.EventId);
                w.WriteNumber("serial", p.Serial);
                w.WriteNumber("page_tier", p.Tier);
                w.WriteNumber("page_tech_value", p.TechValue);
                w.WriteBoolean("chain_page", p.Lead.Length > 0);
            });
        }
        if (ev.LastResult is { } r && r.Serial != _resultSerial)
        {
            _resultSerial = r.Serial;
            Tele.Emit(Cat.Story, "event.result", w =>
            {
                w.WriteNumber("serial", r.Serial);
                w.WriteString("title", r.Title);
                w.WriteStartArray("lines");
                foreach (string line in r.Lines) w.WriteStringValue(line);
                w.WriteEndArray();
            });
        }
        foreach (var c in Run.State.Chains.Instances)
        {
            var now = (c.ChainId, c.Stage, c.PendingResult);
            bool known = _chains.TryGetValue(c.StationId, out var was);
            if (known && was == now) continue;
            _chains[c.StationId] = now;
            Tele.Emit(Cat.Story, known ? "chain.stage" : "chain.start", w =>
            {
                w.WriteString("chain", c.ChainId);
                w.WriteString("station", c.StationId.ToString());
                if (known) w.WriteString("from_stage", was.Stage);
                w.WriteString("stage", c.Stage);
                w.WriteNumber("part", c.Part);
                w.WriteBoolean("ended", c.Ended);
                if (c.PendingResult.Length > 0) w.WriteString("result", c.PendingResult);
                w.WriteStartArray("flags");
                foreach (string f in c.Flags.Order()) w.WriteStringValue(f);
                w.WriteEndArray();
                if (c.Story.Count > 0) w.WriteString("story", c.Story[^1]);
            });
        }
    }

    internal static void OnOutcomeChosen(Run run, SimRoot sim, int serial, int player, Events.OutcomeRules outcome)
    {
        if (Current?.Run != run) return;
        Tele.Emit(Cat.Story, "event.choice", w =>
        {
            w.WriteNumber("serial", serial);
            w.WriteNumber("player", player);
            w.WritePropertyName("outcome");
            Reflect.WriteObject(w, outcome);
        });
    }

    // ---- Economy

    /// <summary>The money of a player before the current change. A player that this session did not know yet starts at the current money.</summary>
    internal int KnownMoney(int player)
    {
        lock (_money)
        {
            if (_money.TryGetValue(player, out int known)) return known;
            int now = Game.GetPlayerState(player, deterministic: true).Money;
            _money[player] = now;
            return now;
        }
    }

    internal void MoneyChanged(int player, int amount, int before, int after, string src, string caller)
    {
        lock (_money) _money[player] = after;
        string ctx = Tele.Path;
        Tele.Emit(Cat.Economy, "econ.money", w =>
        {
            w.WriteNumber("player", player);
            w.WriteNumber("amount", amount);
            w.WriteNumber("before", before);
            w.WriteNumber("after", after);
            w.WriteString("src", src);
            w.WriteString("caller", caller);
            if (ctx.Length > 0) w.WriteString("ctx", ctx);
        });
    }

    void OnFameChanged(object? sender, ValueChangedEventArgs<int> e)
    {
        long t0 = Stats.Enter();
        try
        {
            string caller = TelemetryPatches.Caller();
            string src = TelemetryPatches.Source(Tele.Top, caller);
            Tele.Emit(Cat.Economy, "econ.fame", w =>
            {
                w.WriteNumber("amount", e.NewValue - e.OldValue);
                w.WriteNumber("after", e.NewValue);
                w.WriteString("src", src);
                w.WriteString("caller", caller);
                Tele.Num(w, "std_mission_fame", Run.StandardMissionFamePaid(Run.CurrentTier));
            });
        }
        finally { Stats.Exit(t0); }
    }

    void OnReputationChanged(object? sender, FactionReputationChangedEventArgs e) =>
        Tele.Emit(Cat.Economy, "econ.reputation", w =>
        {
            w.WriteString("faction", e.Faction.ToString());
            w.WriteNumber("from", e.OldValue);
            w.WriteNumber("to", e.NewValue);
        });

    void OnPoiDiscovered(object? sender, Cosmoteer.Simulation.Doodads.POIDoodad poi) =>
        Tele.Emit(Cat.Run, "system.poi", w => w.WriteString("poi", poi.GetType().Name));

    void WriteMoney(Utf8JsonWriter w)
    {
        w.WriteStartObject("money");
        foreach (int p in Game.HumanPlayersIndexes) w.WriteNumber(p.ToString(), Game.GetPlayerState(p, deterministic: true).Money);
        w.WriteEndObject();
    }

    // ---- Missions

    void OnMissionAdded(object? sender, Mission m)
    {
        lock (_accepted) _accepted[m.MissionID.ToString()] = Run.State.GameSeconds;
        _missionsAcceptedInSystem++;
        Tele.Emit(Cat.Missions, "mission.accepted", w =>
        {
            WriteMission(w, m);
            WriteTerms(w, ContractBook.Find(Run, m));
            w.WriteNumber("open_contracts", ContractBook.Open(Run).Count() + (m.Completion == CompletionState.InProgress ? 0 : 1));
        });
        if (Game.Sim is { } sim) Positions(sim, m, "accept");
    }

    /// <summary>Spec 1991: a "mission.positions" event: the fleet and the objects of one mission, or of every open mission.</summary>
    void Positions(SimRoot sim, Mission? m, string why) =>
        Tele.Emit(Cat.Missions, "mission.positions", w =>
        {
            w.WriteString("why", why);
            MissionPositions.Write(w, Run, sim, m);
        });

    /// <summary>Spec 1991: once a second, a mission whose objective states changed gets a positions event.</summary>
    void ObjectiveChanges(SimRoot sim)
    {
        var open = Run.Mode.Missions.Where(m => m.Completion == CompletionState.InProgress).ToList();
        foreach (var m in open)
        {
            string state = MissionPositions.ObjectiveState(m);
            if (_objectiveStates.TryGetValue(m.MissionID, out var was) && was != state) Positions(sim, m, "objective");
            _objectiveStates[m.MissionID] = state;
        }
        foreach (var gone in _objectiveStates.Keys.Except(open.Select(m => m.MissionID)).ToList()) _objectiveStates.Remove(gone);
    }

    void OnMissionRemoved(object? sender, Mission m)
    {
        string result = MissionResult(m);
        if (result == "success") _missionsDoneInSystem++;
        double? since;
        lock (_accepted) since = _accepted.Remove(m.MissionID.ToString(), out double at) ? Run.State.GameSeconds - at : null;
        Tele.Emit(Cat.Missions, "mission.ended", w =>
        {
            WriteMission(w, m);
            w.WriteString("result", result);
            if (since is { } d) Tele.Num(w, "duration_s", d);
            WriteTerms(w, ContractBook.Find(Run, m));
            w.WriteBoolean("sold_out", Run.State.Contracts.SoldOut.Contains(m.MissionID));
        });
    }

    static readonly MethodInfo? ChainMissionEnd = AccessTools.Method(typeof(Chains.ChainRunner), "End");

    /// <summary>The chain result names (success, timeout, lost, fail, abandoned) through the Chains area's classifier.</summary>
    static string MissionResult(Mission m)
    {
        if (ChainMissionEnd?.Invoke(null, [m]) is Chains.MissionEnd end) return Chains.ChainModel.Classify(end);
        return m.Completion switch { CompletionState.Completed => "success", CompletionState.Failed => "fail", _ => "abandoned" };
    }

    /// <summary>
    /// New offers logged in one scan. A system holds 50 to 80 offers at the first scan; logging them all in one tick makes a hitch of
    /// tens of milliseconds while the code paths compile, so the rest wait for the next scans.
    /// </summary>
    const int OffersPerScan = 12;

    void ScanOffers(SimRoot sim)
    {
        if (!Tele.On(Cat.Missions)) return;
        int logged = 0;
        foreach (var (m, list) in ContractBook.Offers(sim))
        {
            if (logged == OffersPerScan) { _nextScan = _simSeconds + 1; break; }
            if (!_offersSeen.Add(m.MissionID)) continue;
            logged++;
            Tele.Emit(Cat.Missions, "mission.offered", w =>
            {
                WriteMission(w, m);
                w.WriteString("list", list is MissionManager ? "log" : list == ((CareerSimModeManager)sim.Mode).SimGlobalAvailableMissions ? "system" :
                    list == Run.Mode.GameGlobalAvailableMissions ? "galaxy" : "station");
                WriteTerms(w, ContractBook.Preview(Run, m));
            });
        }
    }

    static void WriteMission(Utf8JsonWriter w, Mission m)
    {
        w.WriteString("mission", m.MissionID.ToString());
        w.WriteString("type", m.MetatypeID.ToString());
        w.WriteString("name", Ux.MissionTitle.Plain(m));
        w.WriteString("category", m.Metatype.CategoryID.ToString());
        if (m.Faction is { } f) w.WriteString("faction", f.ToString());
        if (m.GetTierRange(m.Game.Sim) is { } tr) { w.WriteNumber("tier_min", tr.Min); w.WriteNumber("tier_max", tr.Max); }
        w.WriteNumber("reward_money", m.GetRewardSortValue(Reward.SortValueType.Money));
        w.WriteNumber("reward_fame", m.GetRewardSortValue(Reward.SortValueType.Fame));
        if (m.GetTimeRemaining() is { } left) Tele.Num(w, "time_left_s", left.Seconds);
    }

    static void WriteTerms(Utf8JsonWriter w, ContractTerms? t)
    {
        if (t is null) return;
        w.WriteStartObject("terms");
        w.WriteNumber("fee", t.Fee);
        w.WriteNumber("bonus", t.Bonus);
        Tele.Num(w, "flat_heat", t.FlatHeat);
        Tele.Num(w, "trail", t.TrailWeight);
        w.WriteString("rival", t.RivalGroup);
        Tele.Num(w, "informant", t.InformantChance);
        w.WriteEndObject();
    }

    // ---- Ships

    void HookSim(SimRoot sim)
    {
        if (_hookedSim is not null) { _hookedSim.Ships.Added -= _shipAdded; _hookedSim.Crew.CrewKilled -= _crewKilled; }
        _hookedSim = sim;
        sim.Ships.Added += _shipAdded ??= Errors.Guarded<Ship>("telemetry ship added", OnShipAdded, local: true);
        sim.Crew.CrewKilled += _crewKilled ??= Errors.Guarded<Cosmoteer.Crew.CrewDeathArgs>("telemetry crew killed", TelemetryPatches.OnCrewKilled, local: true);
        var node = sim.NodeId();
        bool known = _shipsSeen.TryGetValue(node, out var seen);
        _seenHere = seen ??= [];
        _shipsSeen[node] = seen;
        if (known) return;
        // Baseline: every ship that exists at the first visit is part of the system, not a spawn.
        var sides = new Dictionary<string, int>();
        var factions = new Dictionary<string, int>();
        int stasis = 0;
        foreach (Ship ship in sim.Ships)
        {
            seen.Add(ship.UniqueID);
            string side = Side(ship);
            sides[side] = sides.GetValueOrDefault(side) + 1;
            if (FactionRules.GetFaction(ship.Metadata.PlayerIndex) is { } f) factions[f.ID.ToString()] = factions.GetValueOrDefault(f.ID.ToString()) + 1;
        }
        foreach (var s in sim.Stasis)
            if (s is StasisShipSpawner or SimStasisManager.SerializedStasisShip) { seen.Add(s.ReservedObjectID); stasis++; }
        Tele.Emit(Cat.Combat, "combat.census", w =>
        {
            w.WriteStartObject("live");
            foreach (var (k, v) in sides) w.WriteNumber(k, v);
            w.WriteEndObject();
            w.WriteStartObject("factions");
            foreach (var (k, v) in factions) w.WriteNumber(k, v);
            w.WriteEndObject();
            w.WriteNumber("stasis_ships", stasis);
        });
    }

    void OnShipAdded(object? sender, Ship ship)
    {
        // Derelicts are mostly the pieces of a ship that broke apart; combat.destroyed has the ship itself.
        if (ship.IsHumanPlayerShip || ship.IsJunk || !_seenHere.Add(ship.UniqueID)) return;
        long t0 = Stats.Enter();
        try { Tele.Emit(Cat.Combat, "combat.spawn", ship, static (w, s) => { WriteShip(w, s); w.WriteBoolean("from_stasis", false); }); }
        finally { Stats.Exit(t0); }
    }

    /// <summary>Ships that spawn straight into stasis (far from the players) show here; the others show in OnShipAdded.</summary>
    void ScanStasis(SimRoot sim)
    {
        if (!Tele.On(Cat.Combat)) return;
        foreach (var s in sim.Stasis)
        {
            if (s is not (StasisShipSpawner or SimStasisManager.SerializedStasisShip) || s.ObjectAllegiance == -3 || !_seenHere.Add(s.ReservedObjectID)) continue;
            var tags = SimQueries.StasisTags(s);
            Tele.Emit(Cat.Combat, "combat.spawn", w =>
            {
                w.WriteString("ship", s.ReservedObjectID.ToString());
                w.WriteNumber("player", s.ObjectAllegiance);
                if (FactionRules.GetFaction(s.ObjectAllegiance) is { } f) w.WriteString("faction", f.ID.ToString());
                WriteTags(w, tags);
                w.WriteBoolean("from_stasis", true);
                w.WriteBoolean("hunter", tags?.Contains(HunterSpawner.HunterTag) == true);
            });
        }
    }

    /// <summary>Spec 1580: the one side of a ship for every event (FleetTelemetry.SideOf). Outside a session: by the hunter tag and hostility.</summary>
    internal static string Side(Ship ship) =>
        Current is { } s && ship.Sim == s.Game.Sim ? FleetTelemetry.SideOf(s, ship, ship.IsJunk ? TelemetryModel.JunkPlayer : ship.Metadata.PlayerIndex)
        : ship.IsHumanPlayerShip ? "player" : ship.IsJunk ? "derelict" : ship.HasTag(HunterSpawner.HunterTag) ? "hunter" : HostileToPlayers(ship) ? "hostile" : "neutral";

    static bool HostileToPlayers(Ship ship)
    {
        if (ship.Sim?.Mode is not { } mode || ship.Sim.Game is not { } game) return false;
        foreach (int human in game.HumanPlayersIndexes)
            if (mode.AreEnemies(ship.Metadata.PlayerIndex, human)) return true;
        return false;
    }

    internal static void WriteShip(Utf8JsonWriter w, Ship ship)
    {
        w.WriteString("ship", ship.UniqueID.ToString());
        w.WriteString("name", ship.Metadata.PlainShipName);
        w.WriteNumber("player", ship.Metadata.PlayerIndex);
        w.WriteString("side", Side(ship));
        if (FactionRules.GetFaction(ship.Metadata.PlayerIndex) is { } f) w.WriteString("faction", f.ID.ToString());
        WriteTags(w, ship.Tags);
        w.WriteBoolean("hunter", ship.HasTag(HunterSpawner.HunterTag));
        w.WriteNumber("value", ship.BaseBlueprintCost);
        w.WriteNumber("parts", ship.Parts.Count);
        if (ship.AI is { } ai) w.WriteString("ai", ai.Rules.ID.ToString());
        if (ship.Sim is { } sim && SimQueries.FleetCenter(sim) is { } c) Tele.Num(w, "dist", ship.DetWorldCenter.DistanceTo(c));
    }

    static void WriteTags(Utf8JsonWriter w, IEnumerable? tags)
    {
        if (tags is null) return;
        w.WriteStartArray("tags");
        foreach (var t in tags) w.WriteStringValue(t?.ToString());
        w.WriteEndArray();
    }

    // ---- Snapshot

    internal void Snapshot(SimRoot sim, string why)
    {
        if (!Tele.On(Cat.Snapshots)) return;
        Tele.Emit(Cat.Snapshots, "snap", w =>
        {
            var s = Run.State;
            w.WriteString("why", why);
            Tele.Num(w, "stay_s", _simSeconds - _enteredSim);
            Tele.Num(w, "stay_real_s", RealSeconds - _enteredReal);
            WriteUse(w);
            w.WriteString("result", s.Result.ToString());
            w.WriteNumber("stages", s.StagesStarted);
            Tele.Num(w, "notoriety", s.Notoriety);
            w.WriteNumber("peak_tier", s.PeakTier);
            w.WriteNumber("tech_value", TechPrice.Sell(Run));
            Tele.Num(w, "buyer_mult", s.BuyerPriceMultiplier);
            Tele.Num(w, "heat_mult", Run.HeatMultiplier(s.FleetTech));
            Tele.Num(w, "enemy_scale_factor", Scaling.EnemyScale.Factor(sim));
            w.WriteNumber("fame", Run.Mode.PlayerFame);
            WriteMoney(w);
            w.WriteNumber("score", s.Score);
            w.WriteNumber("delivered", s.DeliveredUnits);
            float weight = ContractBook.OpenWeight(Run);
            w.WriteNumber("open_contracts", ContractBook.Open(Run).Count());
            Tele.Num(w, "trail_per_min", ContractBook.TrailPerMinute(Run, weight));
            w.WriteNumber("mission_log", Run.Mode.Missions.Count);
            w.WriteNumber("pending_informants", s.Contracts.Informants.Count);
            w.WriteNumber("waiting_hunter_groups", s.Hunters.Pending.Count);
            w.WriteNumber("events_seen", s.Events.Seen.Values.Sum());
            w.WriteNumber("chains", s.Chains.Instances.Count);
            w.WriteNumber("crew", Game.HumanPlayersIndexes.Sum(sim.Crew.CountCrewForPlayer));
            // Fleet: value, power and parts of each human ship.
            long fleetValue = 0, fleetBlueprint = 0;
            float fleetFirepower = 0;
            int fleetParts = 0, vaults = 0;
            w.WriteStartArray("ships");
            foreach (Ship ship in Vaults.HumanShips(sim).OrderBy(x => x.UniqueID))
            {
                int value = ship.BasePhysicalValue, blueprint = ship.BaseBlueprintCost, parts = ship.Parts.Count, shipVaults = Vaults.VaultParts(ship).Count();
                float fire = ship.Weapons.GetTotalFirePower();
                fleetValue += value; fleetBlueprint += blueprint; fleetParts += parts; fleetFirepower += fire; vaults += shipVaults;
                w.WriteStartObject();
                w.WriteString("ship", ship.UniqueID.ToString());
                w.WriteString("name", ship.Metadata.PlainShipName);
                w.WriteNumber("player", ship.Metadata.PlayerIndex);
                w.WriteNumber("value", value);
                w.WriteNumber("blueprint", blueprint);
                Tele.Num(w, "integrity", blueprint > 0 ? (double)value / blueprint : 1);
                w.WriteNumber("parts", parts);
                Tele.Num(w, "firepower", fire);
                w.WriteNumber("vaults", shipVaults);
                w.WriteNumber("crew", ship.Crew.Assigned.Count);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteNumber("fleet_value", fleetValue);
            w.WriteNumber("fleet_blueprint", fleetBlueprint);
            Tele.Num(w, "fleet_firepower", fleetFirepower);
            w.WriteNumber("fleet_parts", fleetParts);
            w.WriteNumber("vaults", vaults);
            // System: live ships by side.
            var sides = new Dictionary<string, int>();
            foreach (Ship ship in sim.Ships) { string side = Side(ship); sides[side] = sides.GetValueOrDefault(side) + 1; }
            w.WriteStartObject("live");
            foreach (var (k, v) in sides) w.WriteNumber(k, v);
            w.WriteEndObject();
            w.WriteNumber("stasis", sim.Stasis.Count);
            TelemetryPatches.WriteAiSums(w);
            // Spec 1992: where the fleet and the open missions' objects are.
            if (Tele.On(Cat.Missions)) MissionPositions.Write(w, Run, sim);
        });
    }
}
