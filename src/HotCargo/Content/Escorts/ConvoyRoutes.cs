using Cosmoteer.Data;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using HotCargo.Core;
using HotCargo.Missions;

namespace HotCargo.Content.Escorts;

/// <summary>Spec 36, 105: the convoy route rules that the escort and the Blind Courier destinations follow.</summary>
internal static class ConvoyRoutes
{
    /// <summary>
    /// The destination at EscortRouteShare of the nearest gate's distance from the center (spec 36, spec 105: inside the gate ring), with the
    /// straight route <paramref name="sunClearance"/> from every sun. The first direction tried is toward the rules POI. Null drops the
    /// offer: no gate, or no direction fits.
    /// </summary>
    internal static Vector2? Route(SimRoot sim, SpawnedObjectCollection objects, Vector2 start, Vector2 rulesDestination, float sunClearance) =>
        Candidates(sim, objects, start, rulesDestination, sunClearance) is [var first, ..] ? first : null;

    /// <summary>
    /// Every destination that fits the convoy route rules of <see cref="Route"/>, in the order that it tries them. Empty when none fits.
    /// The Blind Courier picks among them (spec 1890).
    /// </summary>
    internal static List<Vector2> Candidates(SimRoot sim, SpawnedObjectCollection objects, Vector2 start, Vector2 rulesDestination, float sunClearance)
    {
        List<System.Numerics.Vector2> Tagged(string tag) =>
            objects.TryGetValue(new ID<SimObjectSpawner>(tag), out var list) ? [.. list.Select(o => N(o.Location.Center))] : [];
        var gates = Tagged("ftl_gate");
        if (gates.Count == 0)
        {
            Log.Info("route offer dropped: no FTL gate in this system");
            return [];
        }
        float reach = gates.Min(g => g.Length());
        float length = MissionArea.TunablesFor(sim.RequireGame()).EscortRouteShare * reach;
        Vector2 toward = rulesDestination - start;
        if (toward == Vector2.Zero) toward = new Vector2(1f, 0f);
        var fits = MissionModel.RouteCandidates(N(start), N(toward), length, reach, sunClearance, Tagged("sun"));
        if (fits.Count == 0) Log.Info($"route offer dropped: no route of {length:0} from {start} inside {reach:0}");
        return [.. fits.Select(d => new Vector2(d.X, d.Y))];
    }

    static System.Numerics.Vector2 N(Vector2 v) => new(v.X, v.Y);
}
