using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>Spec 2632: the runtime of <see cref="ReachStep"/>.</summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoReach")]
internal sealed class ReachRun : StepRun<ReachStep>
{
    /// <summary>The center of the search circle; null without a search radius.</summary>
    [Serialize(Optional = true)] public Vector2? SearchCenter;

    internal override void Start(StepContext c)
    {
        var d = Def(c);
        if (d.Search <= 0f) return;
        // Spec 224: the place lies between 20 % and 60 % of the radius from the circle center, so the circle never centers on it.
        var rand = c.Mission.Stream(c.Step.Name + "/search");
        SearchCenter = c.Mission.SpawnOf(d.Place).Location + Vector2.FromAngle(rand.Direction()) * (d.Search * rand.Single(0.2f, 0.6f));
    }

    internal override Vector2? Tick(StepContext c)
    {
        var d = Def(c);
        var place = c.Mission.SpawnOf(d.Place);
        // A ship place moves with its live ship. When its ships are all gone, the step ends at their last place (the players killed the
        // target from afar).
        bool gone = place.Ships.Count > 0 && !place.Ships.Any(a => a.IsAlive);
        place.Follow();
        // Limit: the distance is center to center, like the objectives it replaces. Hull distance comes with Measure (spec 2631).
        var ship = SimQueries.NearestHumanShip(c.Sim, place.Location);
        if (!gone && (ship is null || ship.DetWorldCenter.DistanceTo(place.Location) > d.Radius(c.T))) return null;
        c.Mission.RemoveMarkers(c.Sim, place);
        return gone ? place.Location : ship!.DetWorldCenter;
    }

    /// <summary>The search circle, else the place with the reach radius; a ship place moves with its ship.</summary>
    internal override Circle? Area(StepContext c)
    {
        var d = Def(c);
        if (SearchCenter is { } center) return new Circle(center, d.Search);
        var place = c.Mission.SpawnOf(d.Place);
        return new Circle(place.Ships.Select(a => a.DetLocation()).OfType<Vector2>().FirstOrDefault(place.Location), d.Radius(c.T));
    }

    internal override Vector2? Where(StepContext c) => c.Mission.SpawnOf(Def(c).Place).Location;

    internal override void Finish(StepContext c)
    {
        var place = c.Mission.SpawnOf(Def(c).Place);
        place.Follow();
        var player = SimQueries.NearestHumanShip(c.Sim, place.Location) ?? throw new InvalidOperationException("no human ship");
        Dev.Autotest.Teleport(player, Dev.Autotest.ClearSpotNear(c.Sim, place.Location, 200f, player.WorldBoundingRadius));
    }
}
