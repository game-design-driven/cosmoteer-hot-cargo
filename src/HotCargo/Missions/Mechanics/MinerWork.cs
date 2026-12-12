using Cosmoteer.Data;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Commands;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using HotCargo.Autonomy;
using HotCargo.Core;

namespace HotCargo.Missions.Mechanics;

/// <summary>
/// Spec 1862, 1864, 137: the work of a civilian miner in its field (the Mining Escort and Claim Jumpers), with vanilla systems: move orders,
/// salvage orders for its mining lasers (<see cref="AutonomyWorld.OrderSalvage"/>) and collect orders for loose ore of its type
/// (<see cref="AutonomyWorld.OrderCollect"/>). Its AI (HotCargoMiner) has no strategy modules, so these orders stand. Sim tick only.
/// </summary>
internal static class MinerWork
{
    /// <summary>Spec 1861: the free room in the miner's hold for the ore.</summary>
    internal static int Room(Ship ship, ID<ResourceRules> ore) => AutonomyWorld.CargoRoom(ship, ore);

    /// <summary>The ore of the type in the miner's hold, also ore that its crew carry.</summary>
    internal static int OreHeld(Ship ship, ID<ResourceRules> ore) => ship.Resources.GetResourceTotal(ore, includeStored: true, includeCarried: true);

    /// <summary>Spec 1864: collect orders for loose ore of the type within radius of the miner's hull. Returns how many nuggets got one.</summary>
    internal static int CollectLoose(SimRoot sim, Ship ship, ID<ResourceRules> ore, float radius)
    {
        var loose = new List<Nugget>();
        for (int i = 0; i < sim.Nuggets.Count; i++)
        {
            var n = sim.Nuggets[i];
            if (n.ResourceType == ore && AutonomyWorld.EdgeDistance(ship, n.DetWorldLocation) <= radius) loose.Add(n);
        }
        AutonomyWorld.OrderCollect(ship, loose);
        return loose.Count;
    }

    /// <summary>
    /// Spec 1862: the nearest asteroid with the ore whose center is in the field and that no sun's heat zone touches. Asteroids drift, so
    /// the heat check runs for each rock too. A rock in stasis counts with its place only.
    /// </summary>
    internal static AsteroidRef? Rock(Ship ship, ID<ResourceRules> ore, Circle field) =>
        AutonomyWorld.NearestAsteroid(ship, Mine(ore), Workable(Hunters.HunterOrders.Sim(ship), field));

    /// <summary>Spec 1862: true for a rock whose center is in the field and that no sun's heat zone touches.</summary>
    internal static Func<AsteroidRef, bool> Workable(SimRoot sim, Circle field)
    {
        var suns = Worlds.HeatZone.Suns(sim);
        return a => a.Center.DistanceTo(field.Center) <= field.Radius && !Worlds.HeatZone.Touches(suns, new Circle(a.Center, a.Radius));
    }

    static CargoSettings Mine(ID<ResourceRules> ore) => new(0, [], [], [ore.ToString()], []);

    /// <summary>
    /// Spec 1862, 1864: one work step in the field. Loose ore of the type within collectRadius gets collect orders, and the miner mines the
    /// nearest asteroid with the ore like an autonomous miner (spec 1070). Returns false when the field has no such asteroid and no
    /// such loose ore is near: the work is done.
    /// </summary>
    internal static bool Step(SimRoot sim, Ship ship, ID<ResourceRules> ore, Circle field, float collectRadius)
    {
        int loose = CollectLoose(sim, ship, ore, collectRadius);
        var a = Run.Current?.T.Autonomy ?? throw new InvalidOperationException("no run for the autonomy tunables");
        if (Rock(ship, ore, field) is not { } rock) return loose > 0;
        if (rock.Live is not { } live)
        {
            MoveTo(ship, rock.Center, null, a.MineDistance);
            return true;
        }
        if (AutonomyWorld.WorkSpot(ship, live, Mine(ore), a.MineDistance, a.MineReach) is { } work) MoveTo(ship, work.Spot, work.Rotation, a.MineDistance * 0.25f);
        if (AutonomyWorld.EdgeDistance(ship, live.DetWorldCenter) - live.WorldBoundingRadius <= a.MineDistance * 3f) AutonomyWorld.OrderSalvage(ship, live, Mine(ore), a.SalvageJobs);
        return true;
    }

    /// <summary>A move order to the point, unless the current order already goes within slack of it (and turns within 10 degrees).</summary>
    internal static void MoveTo(Ship ship, Vector2 to, Direction? rotation, float slack)
    {
        if (ship.Commands.CurConfirmedCommand is MoveCommand { Location: { } at } m && at.DistanceTo(to) <= slack
            && (rotation is not { } r || m.Rotation is { } mr && (float)mr.AngularDistanceTo(r) <= 10f * MathF.PI / 180f)) return;
        ship.Commands.EnqueueCommand(new MoveCommand(ship, ship.Commands.AllocGlobalCommandID(), to, rotation, CollisionAvoidanceFlags.All, isTentative: false),
            append: false, confirmed: true);
    }
}
