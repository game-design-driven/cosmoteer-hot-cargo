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
    /// <summary>Spec 2443: game seconds of the step in the place's system (the deadline clock).</summary>
    [Serialize(Optional = true)] public float Elapsed;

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
        float radius = d.Radius(c.T);
        var ship = c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).FirstOrDefault(s => Distance(s, place.Location, d.Measure) <= radius);
        if (gone || ship is not null)
        {
            c.Mission.RemoveMarkers(c.Sim, place);
            return gone ? place.Location : ship!.DetWorldCenter;
        }
        if (d.Deadline is not { } deadline) return null;
        Elapsed += c.Dt;
        if (Elapsed < deadline(c.T)) return null;
        // Spec 2443: the deadline passed with nobody near enough to see the place: the mission fails.
        if (!c.Sim.Ships.HumanPlayerSignificantShips.Any(s => s.DetWorldCenter.DistanceTo(place.Location) <= c.Sim.Stasis.Rules.StasisLiveRange))
        {
            Log.Info($"content reach {c.Step.Name}: the deadline passed unseen");
            c.Mission.Fail(c.Game, "unseen", d.Unseen, targetLost: false);
            return null;
        }
        Log.Info($"content reach {c.Step.Name}: the deadline passed with a ship near");
        return place.Location;
    }

    static float Distance(Cosmoteer.Ships.Ship s, Vector2 point, HotCargo.Content.Measure measure)
    {
        float d = s.DetWorldCenter.DistanceTo(point);
        return measure switch
        {
            HotCargo.Content.Measure.Center => d,
            HotCargo.Content.Measure.Hull => Math.Max(0f, d - s.DetWorldBoundingCircle.Radius),
            _ => throw new InvalidOperationException($"a Reach measures Center or Hull, not {measure}"),
        };
    }

    internal override string? Fill(StepContext c, Token token) => token.Key switch
    {
        TokenKey.DeadlineLeft => Clock((Def(c).Deadline ?? throw new InvalidOperationException($"{c.Step.Name}: deadline_left needs a Reach with a Deadline"))(c.T) - Elapsed),
        _ => null,
    };

    internal override double? Measure(StepContext c, string name) => name == "elapsed" ? Elapsed : null;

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
