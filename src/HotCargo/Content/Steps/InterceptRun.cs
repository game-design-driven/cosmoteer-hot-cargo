using Cosmoteer.Game;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Ships;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Content.Escorts;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2440 to 2446: the runtime of <see cref="InterceptStep"/> (Close the Pass). The convoy spawns in the step's OnStart row at the
/// entry. Each tick the live convoy ships fly toward the exit at the pace of the schedule point, and the guards keep near the lead ship.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoIntercept")]
internal sealed class InterceptRun : StepRun<InterceptStep>
{
    [Serialize(Optional = true)] public Vector2 Entry;
    [Serialize(Optional = true)] public Vector2 Exit;
    /// <summary>Spec 2446: game seconds since the convoy came. The schedule point moves on with it.</summary>
    [Serialize(Optional = true)] public double RunSeconds;
    /// <summary>Spec 2446: game seconds from the entry until the convoy can reach the exit; 0 until the convoy is live.</summary>
    [Serialize(Optional = true)] public float RunTotalSeconds;
    /// <summary>The red ring on the exit point.</summary>
    [Serialize(Optional = true)] public ObjectID? ExitRingId;

    /// <summary>The name of the convoy ship that reached the exit, for the Through line. UI text only: the mission fails right after the line.</summary>
    string? _throughName;

    Vector2 PassCenter(StepContext c) => c.Mission.SpawnOf(Def(c).Pass).Location;

    internal override void Start(StepContext c)
    {
        var center = PassCenter(c);
        var (entry, exit) = ContentRuntimeModel.PassRun(new(center.X, center.Y), Def(c).RunLength(c.T));
        Entry = new Vector2(entry.X, entry.Y);
        Exit = new Vector2(exit.X, exit.Y);
        ExitRingId = EscortGuard.WarningRing(c.Sim, null, Exit);
        Log.Info($"content intercept {c.Step.Name}: entry {Entry}, exit {Exit}");
    }

    internal override string? Fill(StepContext c, Token token) => token.Key switch
    {
        TokenKey.ThroughShip => _throughName ?? throw new InvalidOperationException($"{c.Step.Name}: no convoy ship got through yet; only the Through line has the ship"),
        _ => null,
    };

    /// <summary>The trigger rows (the convoy spawn) run at the entry.</summary>
    internal override EffectPlace TriggerPlace(StepContext c) => new(Entry);

    ContentObjective.SpawnState? Convoy(StepContext c) => c.Mission.Spawn(Def(c).Convoy);

    IEnumerable<Ship> Live(StepContext c) => Convoy(c)?.Ships.Select(a => a.TargetShip).OfType<Ship>() ?? [];

    internal override Vector2? Tick(StepContext c)
    {
        var d = Def(c);
        // The OnStart row spawns the convoy after the first tick of the step.
        if (Convoy(c) is not { Ships.Count: > 0 } convoy) return null;
        if (RunTotalSeconds <= 0f)
        {
            RunTotalSeconds = d.RunSeconds(c.T) * MathF.Pow(d.FactorPerHullTier(c.T), convoy.HullsAboveTier);
            Log.Info($"content intercept {c.Step.Name}: {convoy.Ships.Count} convoy ships, run {RunTotalSeconds:0} s (hulls {convoy.HullsAboveTier} tiers above)");
        }
        RunSeconds += c.Dt;
        if (!convoy.Ships.Any(a => a.IsAlive)) return PassCenter(c);
        var live = Live(c).ToList();
        foreach (var ship in live)
        {
            // Spec 2443: the shared arrival rule (spec 1877) at the exit point.
            if (ShipDelivery.Arrived(c.Game, ship.DetWorldBoundingCircle, new Circle(Exit, 0f)))
            {
                Log.Info($"content intercept {c.Step.Name}: {ship.Metadata.PlainShipName} reached the exit");
                _throughName = ship.Metadata.XmlShipName;
                if (d.Through is { } through) c.Mission.ChatLine(c.Game, through);
                c.Mission.Fail(c.Game, "through", null, targetLost: false);
                return null;
            }
            // Spec 2442, 2446: straight to the exit, through the pass, at the pace of the schedule point (the escort pace of spec 1887, with
            // that point as the guard). A stop at the pass center first stalled there.
            var spot = Missions.MissionModel.PaceSpot(N(ship.DetWorldCenter), N(Exit), N(Schedule(c)), 0f);
            MoveOrder.To(ship, new Vector2(spot.X, spot.Y), 50f);
        }
        if (d.Guards is { } guards && live.FirstOrDefault() is { } lead && c.Mission.Spawn(guards) is { } escorts)
            foreach (var escort in escorts.Ships.Select(a => a.TargetShip).OfType<Ship>()) MoveOrder.Origin(escort, lead.DetWorldCenter, 300f);
        return null;
    }

    /// <summary>
    /// Spec 2446: the point that runs from the entry through the pass center toward the exit. It reaches the exit's arrival ring (the
    /// delivery gap, spec 1877) after the run time and stops at the exit. Vanilla move orders have no speed cap, so a convoy ship's move
    /// order follows this point: it never runs faster, and a slow hull keeps its own speed.
    /// </summary>
    Vector2 Schedule(StepContext c)
    {
        if (RunTotalSeconds <= 0f) throw new InvalidOperationException($"{c.Step.Name}: the convoy runs without a run time");
        float run = Entry.DistanceTo(Exit), toRing = Math.Max(0f, run - ShipDelivery.Gap(c.Game));
        return Entry + (Exit - Entry).Normalize() * Math.Min(run, toRing * (float)(RunSeconds / RunTotalSeconds));
    }

    ObjectiveTargetShip? Lead(StepContext c) => Convoy(c)?.Ships.FirstOrDefault(a => a.IsAlive);

    internal override ObjectiveTargetShip? StepShip(StepContext c) => Lead(c);

    /// <summary>Tests (ms_shadow): the run from the entry to the exit.</summary>
    internal override (Vector2 From, Vector2 To)? Route(StepContext c) => (Entry, Exit);

    /// <summary>The pass ring, so the map shows where the convoy runs. A ring POI's scale is its radius.</summary>
    internal override Circle? Area(StepContext c)
    {
        var pass = c.Mission.SpawnOf(Def(c).Pass);
        float radius = pass.World.Select(id => c.Sim.Doodads[id]).OfType<Cosmoteer.Simulation.Doodads.POIDoodad>().Select(x => x.WorldUniformScale).DefaultIfEmpty(0f).First();
        return new Circle(pass.Location, radius);
    }

    internal override Vector2? Where(StepContext c) => PassCenter(c);

    /// <summary>Spec 2444: the lead convoy ship while it runs, else the pass.</summary>
    internal override Missions.FocusTarget? Focus(StepContext c) =>
        Lead(c) is { } lead ? new(c.Mission.NodeId, lead.TargetShip, null, lead.DetLocation()) : new(c.Mission.NodeId, null, null, PassCenter(c));

    internal override IEnumerable<ObjectID> Markers => ExitRingId is { } id ? [id] : [];

    /// <summary>Tests (ms_step): every convoy ship goes.</summary>
    internal override void Finish(StepContext c)
    {
        foreach (var ship in Live(c).ToList()) c.Sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
    }

    internal override double? Measure(StepContext c, string name) => name switch
    {
        "alive" => Convoy(c)?.Ships.Count(a => a.IsAlive) ?? 0,
        "lead_to_exit" => Live(c).Select(s => (double)s.DetWorldCenter.DistanceTo(Exit)).DefaultIfEmpty(-1).Min(),
        "run_seconds" => RunSeconds,
        "run_total" => RunTotalSeconds,
        "run_left" => RunTotalSeconds - RunSeconds,
        "exit_ring" => ExitRingId is { } id && c.Sim.Doodads[id] is not null ? 1 : 0,
        _ => null,
    };

    static System.Numerics.Vector2 N(Vector2 v) => new(v.X, v.Y);
}
