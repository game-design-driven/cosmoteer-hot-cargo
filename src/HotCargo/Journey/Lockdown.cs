using Cosmoteer.GalaxyMap;
using Cosmoteer.Localization;
using Cosmoteer.Simulation;
using Halfling.Random;
using HotCargo.Core;
using HotCargo.Ui;

namespace HotCargo.Journey;

/// <summary>
/// Spec 2557 to 2563: the corporate lockdown line on the run map. Systems behind the players' furthest band are closed; of the choices of
/// the players' system, more close as heat rises (LineModel). A closed system stays reachable, but a jump there cuts no heat and hunters
/// wait there. Sim logic: the tick, the system switch and the jump read sim state only, so every co-op machine agrees.
/// </summary>
public static class Lockdown
{
    /// <summary>Set when a switch to a closed system starts (the jump switch of the Factions area), read at the arrival. Not saved: a save never holds a jump.</summary>
    static Run? _closedArrival; // static-state: in-flight jump flag keyed by Run, cleared on SystemEntered and GameStarted

    internal static void Register()
    {
        Run.Hooks.GameStarted += _ => { _closedArrival = null; _view = null; };
        Run.Hooks.Tick += OnTick;
        Run.Hooks.SystemEntered += OnSystemEntered;
    }

    internal static bool Active(Run run) => run.PressureActive && run.T.Journey.LineEnabled && RunMap.IsRunMap(run.Mode);

    static int FurthestBand(Run run) => RunMap.Step(run) - 1;

    /// <summary>
    /// Spec 2558: the choices of a system (its neighbors that are not behind), in close order: side links first, then a seeded order, the
    /// Buyer last (so it never closes).
    /// </summary>
    internal static List<MapNode> Choices(Run run, MapNode from)
    {
        int furthest = FurthestBand(run);
        var buyer = RunMap.BuyerNode(run);
        int band = RunMap.Band(from);
        return from.Connections.Where(n => !LineModel.Behind(RunMap.Band(n), furthest))
            .OrderBy(n => n == buyer ? 1 : 0)
            .ThenBy(n => RunMap.Band(n) == band ? 0 : 1)
            .ThenBy(n => CloseRoll(run, from, n))
            .ThenBy(n => n.UniqueID)
            .ToList();
    }

    static uint CloseRoll(Run run, MapNode from, MapNode to) =>
        new FastRand((ulong)run.Mode.Init.RandSeed ^ 0x4C4F_434B_444FUL ^ (uint)from.UniqueID.GetHashCode(), (ulong)(uint)to.UniqueID.GetHashCode()).UInt32(); // determinism: ObjectID.GetHashCode is the object ID

    /// <summary>Spec 2558: the heat at which this choice of the players' system closes, or null when it never closes.</summary>
    internal static float? Threshold(Run run, MapNode node)
    {
        var choices = Choices(run, run.Game.CurrentMapNode);
        int rank = choices.IndexOf(node);
        return rank < 0 ? null : LineModel.Threshold(rank, choices.Count);
    }

    /// <summary>Spec 2557, 2558: the system is closed now, seen from the players' system.</summary>
    public static bool Closed(Run run, MapNode node)
    {
        if (!Active(run) || node == RunMap.BuyerNode(run)) return false;
        if (node == run.Test.LockdownTestClosed) return true;
        if (LineModel.Behind(RunMap.Band(node), FurthestBand(run))) return true;
        return run.State.Journey.Choices.TryGetValue(node.UniqueID, out var c) && c.Closed;
    }

    /// <summary>The lockdown as the UI shows it: the closed systems and the closing heat of each choice, at one sim tick.</summary>
    internal sealed record View(Run Run, double At, MapNode Current, HashSet<MapNode> ClosedNodes, Dictionary<MapNode, float> Thresholds);

    static View? _view; // static-state: UI map snapshot keyed by (Run, GameSeconds, CurrentMapNode), cleared on GameStarted

    /// <summary>
    /// Spec 872, 2562: the map texts, the tooltips and the relay marks read the lockdown for every node in every frame. They read this
    /// snapshot, built at most once per sim tick (the game time and the players' system key it). UI only: sim code calls Closed.
    /// </summary>
    internal static View UiView(Run run)
    {
        if (_view is { } v && v.Run == run && v.At == run.State.GameSeconds && v.Current == run.Game.CurrentMapNode) return v;
        var current = run.Game.CurrentMapNode;
        var choices = Choices(run, current);
        var thresholds = new Dictionary<MapNode, float>();
        for (int i = 0; i < choices.Count; i++)
            if (LineModel.Threshold(i, choices.Count) is { } level) thresholds[choices[i]] = level;
        return _view = new View(run, run.State.GameSeconds, current, run.Game.Map.Nodes.Where(n => Closed(run, n)).ToHashSet(), thresholds);
    }

    /// <summary>Heat per game second from time now: the projection of the warnings (spec 2561). 0 while gains are blocked.</summary>
    internal static float HeatPerSecond(Run run) => Run.Hooks.HeatGainsBlocked(run) ? 0f : run.TimeHeatPerMinute(run.State.FleetTech) / 60f;

    /// <summary>Spec 2566: the jump dialog line for a jump to a closed system, with what it costs. Null when the destination is open.</summary>
    internal static string? ConfirmLine(Run run, MapNode? destination)
    {
        if (destination is null || !Closed(run, destination)) return null;
        float stored = run.State.NodeHeat.TryGetValue(destination.UniqueID, out float h) ? h : 0f;
        return Format("ConfirmClosedFmt", destination.Name, HeatModel.OnEnterSystem(run.State.Heat, stored, 1f));
    }

    /// <summary>Spec 2559: a switch to a closed system starts (a relay jump or the vanilla switch to own ships). Called from the switch on every machine.</summary>
    internal static void OnSwitch(Run run, MapNode destination) => _closedArrival = Closed(run, destination) ? run : null;

    /// <summary>Spec 2559: the arrival is a jump to a closed system: it keeps all heat.</summary>
    public static bool ArrivalClosed(Run run) => _closedArrival == run;

    static void OnSystemEntered(Run run, bool firstVisit)
    {
        var s = run.State.Journey;
        s.Choices.Clear();
        bool closed = ArrivalClosed(run);
        _closedArrival = null;
        run.Test.LockdownTestClosed = null;
        if (!closed || !Active(run)) return;
        // Spec 2560: hunters wait in a closed system. They attack after a short delay, when the fleet is in the system.
        s.ClosedWaveAt = run.State.GameSeconds + run.T.Journey.ClosedWaveDelaySeconds;
        Log.Info($"lockdown: jump into closed system {run.Game.CurrentMapNode.Name}, hunters at {s.ClosedWaveAt:0}s");
        string line = Format("ArrivalClosedFmt", run.Game.CurrentMapNode.Name);
        Run.OnNextFrame(() => { UxKit.ChatLine(run.Game, line); UxKit.CenterText(run.Game, Text("ArrivalClosedCenter")); });
    }

    static void OnTick(Run run, SimRoot sim, double dt) => Errors.Guard("lockdown line", () =>
    {
        if (!Active(run)) return;
        var s = run.State.Journey;
        var t = run.T.Journey;
        if (s.ClosedWaveAt >= 0 && run.State.GameSeconds >= s.ClosedWaveAt)
        {
            s.ClosedWaveAt = -1;
            Run.Hooks.StartHunterResponse(run, sim, t.ClosedWaveStage);
        }
        var choices = Choices(run, run.Game.CurrentMapNode);
        float rate = HeatPerSecond(run);
        for (int i = 0; i < choices.Count; i++)
        {
            var node = choices[i];
            var before = s.Choices.TryGetValue(node.UniqueID, out var c) ? c.Value : ChoiceState.Fresh;
            float? level = LineModel.Threshold(i, choices.Count);
            var (after, notice) = LineModel.Tick(before, level, run.State.Heat, rate, run.State.GameSeconds,
                t.LineFirstWarningSeconds, t.LineLastWarningSeconds);
            if (after != before) s.Choices[node.UniqueID] = ChoiceRecord.From(after);
            if (notice != LineNotice.None) Notify(run, node, notice, level, rate);
        }
    });

    /// <summary>Spec 2561: a chat line for each notice, and a center text when a choice closes. GUI on the next frame.</summary>
    static void Notify(Run run, MapNode node, LineNotice notice, float? level, float rate)
    {
        double? seconds = level is { } l ? LineModel.SecondsTo(l, run.State.Heat, rate) : null;
        var grace = run.State.Journey.Choices.TryGetValue(node.UniqueID, out var c) ? c.GraceUntil - run.State.GameSeconds : 0;
        double left = Math.Max(0, Math.Max(seconds ?? 0, grace));
        string clock = $"{(int)left / 60}:{(int)left % 60:00}";
        string? line = notice switch
        {
            LineNotice.FirstWarning or LineNotice.LastWarning => Format("WarnFmt", node.Name, clock, level ?? 0f),
            LineNotice.Closed => Format("ClosedFmt", node.Name),
            LineNotice.Reopened => Format("ReopenedFmt", node.Name),
            _ => null,
        };
        if (line is null) return;
        Log.Info($"lockdown: {notice} {node.Name} (heat {run.State.Heat:0.0}, closes at {level:0.0})");
        Run.OnNextFrame(() =>
        {
            UxKit.ChatLine(run.Game, line);
            if (notice == LineNotice.Closed) UxKit.CenterText(run.Game, Format("ClosedCenterFmt", node.Name));
        });
    }

    internal static string Text(string key) => Strings.GetText("HotCargoJourney/" + key);

    internal static string Format(string key, params object?[] args) => Strings.FormatText("HotCargoJourney/" + key, args);
}
