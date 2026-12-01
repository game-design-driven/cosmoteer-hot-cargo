using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>Spec 2632: the runtime of a <see cref="DefeatStep"/> of an outcome spawn. A defeat of an offer spawn is vanilla DefeatShips.</summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoDefeat")]
internal sealed class DefeatRun : StepRun<DefeatStep>
{
    internal override Vector2? Tick(StepContext c)
    {
        var s = c.Mission.SpawnOf(Def(c).Target);
        return s.Ships.Any(a => a.IsAlive) ? null : s.Location;
    }

    /// <summary>The middle of the live ships, so the map shows the fight.</summary>
    internal override Circle? Area(StepContext c)
    {
        var live = c.Mission.SpawnOf(Def(c).Target).Ships.Where(a => a.IsAlive).Select(a => a.DetLocation()).OfType<Vector2>().ToList();
        if (live.Count == 0) return null;
        var center = new Vector2(live.Average(v => v.X), live.Average(v => v.Y));
        // Limit: a fixed margin around the spread of the ships. Revisit if a defeat spawn spreads wider than a ring reads well.
        return new Circle(center, live.Max(v => v.DistanceTo(center)) + 1500f);
    }

    internal override void Finish(StepContext c)
    {
        foreach (var a in c.Mission.SpawnOf(Def(c).Target).Ships)
            if (a.TargetShip is { } ship) c.Sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
    }

    internal override double? Measure(StepContext c, string name) => name switch
    {
        "left" => c.Mission.SpawnOf(Def(c).Target).Ships.Count(a => a.IsAlive),
        _ => null,
    };

    internal override int Shown(StepContext c) => c.Mission.SpawnOf(Def(c).Target).Ships.Count(a => a.IsAlive);
}
