using Cosmoteer.Game;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using HotCargo.Core;

namespace HotCargo.Cut;

/// <summary>
/// Entry point of the Cut area (spec 2460 to 2472). The player draws a cut line in the build window (<see cref="CutTool"/>); an MP input
/// makes it an order; the sim tick keeps one crew job for each edge that needs work and splits the ship when every edge is done.
/// </summary>
public static class CutArea
{
    /// <summary>The first new piece of the newest split, for the tests. Not run state.</summary>
    internal static ObjectID? LastPiece; // static-state: autotest diagnostic handle to last cut piece

    public static void Register()
    {
        Run.Hooks.Tick += (run, sim, dt) => Errors.Guard("cut tick", () => OnTick(run, sim));
        CutDraw.Register();
        CutTool.Register();
        CutAutotest.Register();
    }

    /// <summary>Spec 2462, 2470: why a line cannot become an order on the ship now, or null when it can.</summary>
    internal static CutVerdict? Refusal(Ship ship, IReadOnlyList<Edge> edges, out CutCheck? check)
    {
        check = null;
        if (!ship.IsConstructionLegal || ship.Ftl.IsPreparingToJump) return CutVerdict.NotNow;
        check = CutModel.Check(CutShip.Grid(ship.Parts).Grid, edges);
        return check.Verdict == CutVerdict.Ok ? null : check.Verdict;
    }

    /// <summary>Spec 2463: makes or replaces the ship's order. Sim only (an MP input or a test command in single player).</summary>
    internal static bool Order(Run run, Ship ship, IReadOnlyList<Edge> edges, bool pending)
    {
        if (!run.T.Cut.Enabled || Refusal(ship, edges, out var check) is not null || check is null) return false;
        var layout = CutShip.Grid(ship.Parts);
        int stay = CutModel.StayPiece(check.Pieces, i => layout.Parts[i].Rules.ContiguityOriginPriority, i => CutShip.Area(layout.Parts[i]));
        var orders = run.State.Cut.Orders;
        var old = orders.FirstOrDefault(o => o.Ship == ship.UniqueID);
        var order = new CutOrder { Ship = ship.UniqueID, Pending = pending };
        foreach (var e in edges.Distinct())
        {
            var work = CutModel.WorkCell(layout.Grid, check.Pieces, stay, e);
            var kept = old?.Edges.FirstOrDefault(o => o.Edge == e);
            order.Edges.Add(new CutEdge
            {
                X = e.X, Y = e.Y, Down = e.Down, WorkX = work.X, WorkY = work.Y,
                Work = kept?.Work ?? 0f,
                Done = !check.Work.Contains(e),
            });
        }
        if (old is not null) End(ship, old, orders);
        orders.Add(order);
        Log.Info($"cut: {(pending ? "pending " : "")}order on {ship.Metadata.PlainShipName}, {check.Work.Count} edges need work{(old is null ? "" : " (replaces the old order)")}");
        return true;
    }

    /// <summary>Spec 2475: "Make it so" applies the ship's pending order, so the work starts. Sim only.</summary>
    internal static void Apply(Run run, Ship ship)
    {
        if (run.State.Cut.Orders.FirstOrDefault(o => o.Ship == ship.UniqueID && o.Pending) is not { } order) return;
        order.Pending = false;
        Log.Info($"cut: order on {ship.Metadata.PlainShipName} applied");
    }

    /// <summary>Spec 2475: "Discard changes" drops the ship's pending order. Sim only.</summary>
    internal static void Discard(Run run, Ship ship)
    {
        var orders = run.State.Cut.Orders;
        if (orders.FirstOrDefault(o => o.Ship == ship.UniqueID && o.Pending) is not { } order) return;
        End(ship, order, orders);
        Log.Info($"cut: pending order on {ship.Metadata.PlainShipName} discarded");
    }

    /// <summary>Spec 2463: cancels the ship's order. Sim only.</summary>
    internal static void Cancel(Run run, Ship ship)
    {
        var orders = run.State.Cut.Orders;
        if (orders.FirstOrDefault(o => o.Ship == ship.UniqueID) is not { } order) return;
        End(ship, order, orders);
        Log.Info($"cut: order on {ship.Metadata.PlainShipName} canceled");
    }

    static void End(Ship? ship, CutOrder order, List<CutOrder> orders)
    {
        foreach (var e in order.Edges) DropJob(ship, e);
        orders.Remove(order);
    }

    /// <summary>
    /// Spec 2464, 2467, 2486: one crew job for each edge that still needs work. An edge whose work ended or that no longer needs work
    /// is done and loses its job; a missing job (after a load or a split) is made again.
    /// </summary>
    internal static void KeepJobs(Ship ship, List<CutEdge> edges, Func<Edge, bool> needsWork, Func<Run, float> seconds, string nameKey, string what)
    {
        foreach (var e in edges)
        {
            if (!e.Done && !needsWork(e.Edge))
            {
                e.Done = true;
                Log.Info($"{what}: edge {e.X},{e.Y} {(e.Down ? "down" : "right")} on {ship.Metadata.PlainShipName} needs no more work at {e.Work:0.0} s");
            }
            if (e.Done) DropJob(ship, e);
            else if (e.Job?.Ship != ship)
            {
                e.Job = new EdgeJob(e, seconds, nameKey);
                ship.Jobs.AddJob(e.Job);
            }
        }
    }

    internal static void DropJob(Ship? ship, CutEdge e)
    {
        if (e.Job is { } job && ship is not null && job.Ship == ship) ship.Jobs.RemoveJob(job, unassignCrew: true);
        e.Job = null;
    }

    static void OnTick(Run run, SimRoot sim)
    {
        var orders = run.State.Cut.Orders;
        foreach (var order in orders.ToList())
        {
            var ship = sim.Ships[order.Ship];
            if (ship is null)
            {
                // Spec 2467: the ship is gone or in another system.
                End(null, order, orders);
                Log.Info("cut: an order ended, its ship is not in this system");
                continue;
            }
            if (!run.T.Cut.Enabled) continue;
            if (order.Pending)
            {
                foreach (var e in order.Edges) DropJob(ship, e);
                continue;
            }
            KeepJobs(ship, order.Edges, e => CutShip.NeedsWork(ship, e), r => r.T.Cut.EdgeSeconds, "HotCargoCut/JobName", "cut");
            if (order.Edges.All(e => e.Done)) Finish(run, sim, ship, order, orders);
        }
    }

    /// <summary>Spec 2465 to 2467: the split and the design trim when every edge is done.</summary>
    static void Finish(Run run, SimRoot sim, Ship ship, CutOrder order, List<CutOrder> orders)
    {
        End(ship, order, orders);
        var gaps = order.Edges.Select(e => e.Edge).ToHashSet();
        var before = sim.Ships.Select(s => s.UniqueID).ToHashSet();
        if (!CutShip.Split(ship, gaps))
        {
            Log.Info($"cut: {ship.Metadata.PlainShipName} did not split");
            if (ship.IsHumanPlayerShip) Ux.UxKit.ChatLine(sim.RequireGame(), Cosmoteer.Localization.Strings.GetText("HotCargoCut/NoSplit"));
            return;
        }
        CutDraw.Clunk(); // determinism: a sound only, nothing in the sim reads it
        int trimmed = CutShip.TrimDesign(ship, gaps);
        run.State.Cut.Splits++;
        var pieces = sim.Ships.Where(s => !before.Contains(s.UniqueID)).OrderBy(s => s.UniqueID).ToList();
        LastPiece = pieces.FirstOrDefault()?.UniqueID;
        foreach (var piece in pieces) CutShip.PushApart(ship, piece, run.T.Cut.SeparationSpeed);
        Log.Info($"cut: {ship.Metadata.PlainShipName} split, the design lost {trimmed} parts; new pieces: "
            + string.Join(", ", pieces.Select(p => $"{p.UniqueID} ({p.Parts.Count} parts, player {p.Metadata.PlayerIndex}, junk {p.IsJunk})")));
    }
}
