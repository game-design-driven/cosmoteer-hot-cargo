using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Ships;
using Halfling.Geometry;
using Halfling.Physics2D.Dynamics.Drag;
using HotCargo.Core;

namespace HotCargo.Dev;

/// <summary>
/// Test only. The escort numbers (spec 1881, 1887) and the Close the Pass pace (spec 2445) come from these lines.
/// ship_stats &lt;tag&gt; &lt;tier&gt;: every built-in ship with the tag at the tier spawns once in a grid near the fleet (neutral).
/// ship_stats_report, a few seconds later (crews board, parts come online): one log line with the 25th, 50th and 75th percentile of
/// the longest finite weapon range, sight radius, radar radius, hull radius and top speed of those ships, then it removes them.
/// </summary>
static class ShipStatsAutotest
{
    static readonly List<(BuiltinShipRules Rules, Ship Ship)> Spawned = [];
    static string _label = "";

    internal static void Register()
    {
        Autotest.Commands["ship_stats"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var tag = new ID<BuiltinShipTag>(p[0]);
            int tier = int.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
            var sim = Autotest.RequireRun().Game.Sim;
            var center = Autotest.ClearSpotNear(sim, SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships"), 1200f, 400f);
            var ships = GameApp.Rules.BuiltinShips.Where(b => b.Tier == tier && b.Tags?.Contains(tag) == true).OrderBy(b => b.ID.ToString(), StringComparer.Ordinal).ToList();
            int side = (int)MathF.Ceiling(MathF.Sqrt(ships.Count));
            const float step = 250f;
            for (int i = 0; i < ships.Count; i++)
            {
                var at = center + new Vector2((i % side - side / 2f) * step, (i / side - side / 2f) * step);
                var spawner = new Cosmoteer.Simulation.Stasis.StasisShipSpawner(sim, ships[i].ID, at, Cosmoteer.Generators.Simulation.SpawnedShipFeatures.None, 11UL) { ObjectAllegiance = -1 };
                spawner.Spawn(sim);
                Spawned.Add((ships[i], sim.Ships[spawner.ReservedObjectID] ?? throw new InvalidOperationException($"{ships[i].ID} did not spawn")));
            }
            _label = $"{tag} tier {tier}";
        };
        Autotest.Commands["ship_stats_report"] = _ =>
        {
            var sim = Autotest.RequireRun().Game.Sim;
            var rows = Spawned.Select(s => Measure(s.Rules, s.Ship)).ToList();
            foreach (var (_, ship) in Spawned) if (sim.Ships.Contains(ship)) sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
            Spawned.Clear();
            var finite = rows.Where(r => float.IsFinite(r.Weapon)).ToList();
            Log.Info($"AUTOTEST ship_stats {_label}: {rows.Count} ships; weapon {P(finite, r => r.Weapon)} ({rows.Count - finite.Count} with unlimited range); "
                + $"sight {P(rows, r => r.Sight)}; radar {P(rows, r => r.Radar)}; radius {P(rows, r => r.Radius)}; speed {P(rows, r => r.Speed)}");
        };
    }

    record Row(float Weapon, float Sight, float Radar, float Radius, float Speed);

    static Row Measure(BuiltinShipRules b, Ship ship)
    {
        float weapon = 0f;
        foreach (var w in ship.Weapons)
            if (!w.Rules.IsDefensiveOnly && w.GetEffectiveRange(Cosmoteer.Ships.Parts.Weapons.WeaponCoverageMode.Confirmed) is var r && float.IsFinite(r)) weapon = Math.Max(weapon, r);
        var row = new Row(weapon, ship.Sensors.SightRadius, ship.Sensors.RadarRadius, ship.WorldBoundingRadius, TopSpeed(ship));
        Log.Info($"AUTOTEST ship_stats {b.ID} tier {b.Tier} parts {ship.Parts.Count}: {row}");
        return row;
    }

    /// <summary>
    /// The speed at which forward thrust equals the drag of base_ship.rules LinearDrag. Its solver applies the stronger of two dampings:
    /// dv/dt = -c v^e and dv/dt = -m v (MinDampingCoefficient). So the top speed is the lower of (a / c)^(1/e) and a / m.
    /// </summary>
    static float TopSpeed(Ship ship)
    {
        var drag = ship.Physics.Body?.LinearDragSolver as ExponentialLinearDragSolver ?? throw new InvalidOperationException($"{ship.Metadata.PlainShipName} has no exponential drag");
        var forward = Vector2.FromAngle(ship.FlightDirection);
        var sim = ship.Sim ?? throw new InvalidOperationException("ship not in a sim");
        float a = ship.Thrusters.CalculateMaximumAccelerationAndRampTimeCached(new System.Numerics.Vector3(forward.X, forward.Y, 0f), sim.FixedUpdater.Interval,
            GameApp.Rules.Commands.Move.ThrusterSRFFactors, Cosmoteer.Ships.Parts.Thrusters.ThrusterManager.ActivationRangeType.Unclamped).Accel;
        float cubic = MathF.Pow(a / drag.Coefficient, 1f / drag.Exponent);
        return drag.MinDampingCoefficient > 0f ? Math.Min(cubic, a / drag.MinDampingCoefficient) : cubic;
    }

    static string P(List<Row> rows, Func<Row, float> f)
    {
        if (rows.Count == 0) return "none";
        var v = rows.Select(f).Order().ToList();
        float At(float q) => v[(int)MathF.Round(q * (v.Count - 1))];
        return $"{At(0.25f):0}/{At(0.5f):0}/{At(0.75f):0}";
    }
}
