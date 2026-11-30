using HotCargo.Core;
using PartAt = HotCargo.Core.ShipBuilder.PartAt;

namespace HotCargo.Events;

/// <summary>
/// Spec 2605, 2606: ship designs of event stories, built from vanilla parts (ShipBuilder) and published as built-in ships
/// (ShipDesigns). Rotation 0 faces up (-y); a part's cell is the top left of its rotated footprint. A corridor spine runs down x = 0.
/// </summary>
internal static class EventShips
{
    /// <summary>
    /// The front of a small hull: an airlock at the nose, the control room left of the spine, a small crew bunk right of it, armor over
    /// the control room, and braking thrusters on the flanks. Rows y = -2 to 1. The Escape Pod and the Odd Merchant's front hull.
    /// </summary>
    static readonly PartAt[] Cockpit =
    [
        new("cosmoteer.corridor", 0, -1, 0),
        new("cosmoteer.corridor", 0, 0, 0),
        new("cosmoteer.airlock", 0, -2, 0),
        new("cosmoteer.control_room_small", -2, -1, 0),
        new("cosmoteer.crew_quarters_small", 1, 0, 0),
        new("cosmoteer.armor", -2, -2, 0),
        new("cosmoteer.armor", -1, -2, 0),
        // Braking thrusters: each touches a part that crew can bring batteries through (the control room, the spine).
        new("cosmoteer.thruster_small", -3, -1, 2),
        new("cosmoteer.thruster_small", 1, -2, 2),
    ];

    /// <summary>
    /// Spec 2605: The Defector's escape pod. The cockpit with a small reactor and a fire extinguisher behind it, and small thrusters at the
    /// tail: a crewed lifeboat, smaller than any vanilla ship, with no weapons and no cargo.
    /// </summary>
    internal static readonly PartAt[] EscapePod =
    [
        .. Cockpit,
        new("cosmoteer.corridor", 0, 1, 0),
        new("cosmoteer.corridor", 0, 2, 0),
        new("cosmoteer.reactor_small", -2, 1, 0),
        new("cosmoteer.fire_extinguisher", 0, 3, 2),
        new("cosmoteer.thruster_small", -2, 3, 0),
        new("cosmoteer.thruster_small", -1, 3, 0),
        new("cosmoteer.thruster_small", 1, 2, 0),
    ];

    /// <summary>
    /// Spec 2606: The Odd Merchant's ship, three hulls welded along one corridor: the cockpit in front; a cargo hull in the middle, pushed to
    /// the right, with two cargo bays and the merchant's crew quarters; an engine hull at the back, pushed to the left. The hulls do not line up,
    /// so the ship reads as parts of three ships.
    /// </summary>
    internal static readonly PartAt[] OddMerchant =
    [
        .. Cockpit,
        // The weld: a corridor across the seam, which the crew quarters open onto.
        new("cosmoteer.corridor", 0, 1, 0),
        new("cosmoteer.corridor", 0, 2, 0),
        new("cosmoteer.corridor", -1, 2, 0),
        new("cosmoteer.corridor", -2, 2, 0),
        // The cargo hull.
        new("cosmoteer.corridor", 0, 3, 0),
        new("cosmoteer.corridor", 0, 4, 0),
        new("cosmoteer.corridor", 0, 5, 0),
        new("cosmoteer.corridor", 0, 6, 0),
        new("cosmoteer.storage_3x2", 1, 3, 0),
        new("cosmoteer.storage_3x2", 1, 5, 0),
        new("cosmoteer.crew_quarters_med", -2, 3, 0),
        new("cosmoteer.armor", 4, 3, 0),
        new("cosmoteer.armor", 4, 4, 0),
        new("cosmoteer.armor", 4, 5, 0),
        new("cosmoteer.armor", 4, 6, 0),
        new("cosmoteer.armor", -3, 3, 0),
        new("cosmoteer.armor", -3, 4, 0),
        // The engine hull.
        new("cosmoteer.corridor", 0, 7, 0),
        new("cosmoteer.corridor", 0, 8, 0),
        new("cosmoteer.reactor_small", -2, 7, 0),
        new("cosmoteer.corridor", 0, 9, 0),
        new("cosmoteer.fire_extinguisher", 0, 10, 2),
        new("cosmoteer.thruster_small", -2, 9, 0),
        new("cosmoteer.thruster_small", -1, 9, 0),
        new("cosmoteer.thruster_small", 1, 9, 0),
        new("cosmoteer.thruster_small", -4, 7, 1),
        new("cosmoteer.thruster_small", 1, 7, 3),
        new("cosmoteer.armor", -3, 8, 0),
    ];

    /// <summary>Roof panels of the cockpit, in light decal color 2, like the light panels of vanilla civilian ships.</summary>
    static readonly ShipBuilder.DecalAt[] CockpitDecals =
    [
        new(1, "box", -2, -2, 2, 3), new(1, "box", 1, 0, 1, 2), new(2, "stripe_chevron", 0, -1, 1, 2),
    ];

    /// <summary>The pod: the cockpit panels, and the reactor housing behind them.</summary>
    static readonly ShipBuilder.DecalAt[] EscapePodDecals = [.. CockpitDecals, new(1, "box", -2, 1, 2, 2)];

    /// <summary>The merchant: each hull in another decal color (light front, mid-tone cargo hull, dark engine hull), so the welds show.</summary>
    static readonly ShipBuilder.DecalAt[] OddMerchantDecals =
    [
        .. CockpitDecals,
        new(0, "box", 1, 3, 3, 4), new(0, "box", -2, 3, 2, 2), new(0, "shape_caution_diamond", 2, 4, 2, 2),
        new(2, "box", -2, 7, 2, 2),
    ];

    /// <summary>Spec 2600: both fly for the local faction (FactionCivilian), so one copy per faction.</summary>
    internal static void Register() => ShipDesigns.Add(() =>
    [
        new("Escape Pod", "hc_escape_pod", "hc_escape_pod", EscapePod, PerFaction: true, ship => ShipBuilder.AddDecals(ship, EscapePodDecals)),
        new("Three Hulls", "hc_odd_merchant", "hc_odd_merchant", OddMerchant, PerFaction: true, ship => ShipBuilder.AddDecals(ship, OddMerchantDecals)),
    ]);
}
