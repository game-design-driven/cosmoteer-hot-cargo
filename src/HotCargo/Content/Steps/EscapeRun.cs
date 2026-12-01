using Cosmoteer.Data;
using Cosmoteer.Resources;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2632: the runtime of <see cref="EscapeStep"/> (the Sundive escape). Completes when a human ship that holds the item is out of
/// every heat zone; fails when no unit is left in the fleet or loose in the system.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoEscape")]
internal sealed class EscapeRun : StepRun<EscapeStep>
{
    static float Depth(StepContext c, Vector2 at) => (ContentEffects.HeatDepth ?? throw new InvalidOperationException("the Worlds area set no HeatDepth"))(c.Sim, at);

    internal override Vector2? Tick(StepContext c)
    {
        var d = Def(c);
        var item = new ID<ResourceRules>(d.Item.Value);
        // During a jump no human ship is in any system, so the count reads 0 without a loss.
        if (Events.HandOverObjective.FleetHere(c.Sim) && Events.HandOverObjective.UnitsLeft(c.Sim, item) == 0)
        {
            Log.Info($"content escape {c.Step.Name}: no {d.Item.Value} left in the fleet or the system");
            c.Mission.Fail(c.Game, "item_lost", d.LostText);
            return null;
        }
        var clear = c.Sim.Ships.HumanPlayerShips.OrderBy(s => s.UniqueID).FirstOrDefault(s =>
            s.Resources.GetResourceTotal(item, includeStored: true, includeCarried: true) > 0 && Depth(c, s.DetWorldCenter) <= 0f);
        if (clear is null) return null;
        Log.Info($"content escape {c.Step.Name}: {clear.Name} left the heat with {d.Item.Value}");
        return clear.DetWorldCenter;
    }

    internal override IEnumerable<ResourceId> Cargo(StepContext c) => [Def(c).Item];

    /// <summary>Tests (ms_step): the ship that holds the item goes far from every sun.</summary>
    internal override void Finish(StepContext c)
    {
        var item = new ID<ResourceRules>(Def(c).Item.Value);
        var ship = c.Sim.Ships.HumanPlayerShips.OrderBy(s => s.UniqueID).FirstOrDefault(s => s.Resources.GetResourceTotal(item, includeStored: true, includeCarried: true) > 0)
            ?? throw new InvalidOperationException("no human ship holds the item");
        var spot = ship.DetWorldCenter;
        for (int i = 0; i < 40 && Depth(c, spot) > 0f; i++) spot *= 1.25f;
        Dev.Autotest.Teleport(ship, Dev.Autotest.ClearSpotNear(c.Sim, spot, 200f, ship.WorldBoundingRadius));
    }
}
