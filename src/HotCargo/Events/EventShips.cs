using HotCargo.Core;
using PartAt = HotCargo.Core.ShipBuilder.PartAt;

namespace HotCargo.Events;

/// <summary>
/// Spec 2605: ship designs of event stories, built from vanilla parts (ShipBuilder) and published as built-in ships
/// (ShipDesigns). Rotation 0 faces up (-y); a part's cell is the top left of its rotated footprint. A corridor spine runs down x = 0.
/// </summary>
internal static class EventShips
{
    /// <summary>
    /// The front of a small hull: an airlock at the nose, the control room left of the spine, a small crew bunk right of it, armor over
    /// the control room, and braking thrusters on the flanks. Rows y = -2 to 1. The front of the Escape Pod.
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

    /// <summary>Roof panels of the cockpit, in light decal color 2, like the light panels of vanilla civilian ships.</summary>
    static readonly ShipBuilder.DecalAt[] CockpitDecals =
    [
        new(1, "box", -2, -2, 2, 3), new(1, "box", 1, 0, 1, 2), new(2, "stripe_chevron", 0, -1, 1, 2),
    ];

    /// <summary>The pod: the cockpit panels, and the reactor housing behind them.</summary>
    static readonly ShipBuilder.DecalAt[] EscapePodDecals = [.. CockpitDecals, new(1, "box", -2, 1, 2, 2)];

    /// <summary>Spec 2600: it flies for the local faction (FactionCivilian), so one copy per faction.</summary>
    internal static void Register() => ShipDesigns.Add(() =>
    [
        new("Escape Pod", "hc_escape_pod", "hc_escape_pod", EscapePod, PerFaction: true, ship => ShipBuilder.AddDecals(ship, EscapePodDecals)),
    ]);
}
