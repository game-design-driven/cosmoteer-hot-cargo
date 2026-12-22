using Cosmoteer.Ships;
using Halfling.Geometry;

namespace HotCargo.Hunters;

/// <summary>Orders that other areas give to hunters. The command helpers are in Core/ShipOrders.cs.</summary>
public static class HunterOrders
{
    /// <summary>
    /// Run in the hunter override module (HcOverride), above every hunter tactic except fall back, call and flee, in list order. True
    /// means another area gave the ship its orders this AI tick (the Pursuit: a reporting scout or a blockade ship, spec 911 and 916; the
    /// station attack: a raider, spec 93). Areas add theirs at registration. AI tick: sim state only.
    /// </summary>
    public static readonly List<Func<Ship, bool>> Overrides = [];

    /// <summary>
    /// A hunter in stasis moves to this point instead of the nearest human ship, when another area returns one (the Pursuit, spec 911).
    /// Arguments: sim, the ship ID of the stasis spawner. Sim state only.
    /// </summary>
    public static Func<Cosmoteer.Simulation.SimRoot, Cosmoteer.Game.ObjectID, Vector2?> StasisGoal = (_, _) => null;
}
