using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Factions;
using Cosmoteer.Localization;
using Cosmoteer.Ships;
using Cosmoteer.Ships.AI;
using Cosmoteer.Ships.Paint;
using Halfling;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Random;
using HotCargo.Core;
using PartAt = HotCargo.Core.ShipBuilder.PartAt;

namespace HotCargo.Missions.Mechanics;

/// <summary>
/// Spec 1868, 1869: the Mining Escort miner, a civilian ore tender built from vanilla parts (<see cref="ShipBuilder"/>). A two-wide corridor
/// spine runs from the nose to the tail, so the collector beam sits on the center line. Rotation 0 faces the nose (up, -y).
/// </summary>
internal static class MinerShip
{
    internal static readonly ID<ShipAIRules> AiId = new("HotCargoMiner");

    /// <summary>
    /// Nose: a mining laser on each side, their 270 degree arcs forward, and the manipulator beam (the collector) between them on the
    /// center line. Behind them the control room and the reactor, with a braking thruster on each flank. Then two storage bays (the hold:
    /// 80 hyperium or 40 iron, spec 1870) with an airlock and a side thruster on each flank close to where the ore falls (the crew
    /// fetch it through them), two crew quarters with their doors into the bays, two fire extinguishers on the spine (one at its nose, one at its end), and six medium thrusters
    /// at the tail. Each part touches one placed before it. Every small thruster touches a room that crew walk (control room, reactor, bay),
    /// so crew bring it batteries: quarters let no crew through, and crew_quarters_med has doors on its top side only.
    /// </summary>
    internal static readonly PartAt[] Layout = BuildLayout();

    static PartAt[] BuildLayout()
    {
        var parts = new List<PartAt>();
        for (int y = -4; y <= 1; y++)
        {
            // Two fire extinguishers: the spine's last left tile (its door up into the spine) and its first right tile (its door down).
            // Each crew run takes an extinguisher's whole 300 foam and it restocks in 15 s (vanilla fire_extinguisher.rules, fire.rules
            // AlwaysRequestMaxResources), so one extinguisher lets one crew fight fire at a time: a fire on four parts spread
            // (test mechanics-claim-fire).
            // The last right tile and the first left tile stay corridors: the tail thrusters and the nose parts get crew and batteries through them.
            parts.Add(y == 1 ? new("cosmoteer.fire_extinguisher", 0, y, 2) : new("cosmoteer.corridor", 0, y, 0));
            parts.Add(y == -4 ? new("cosmoteer.fire_extinguisher", 1, y, 0) : new("cosmoteer.corridor", 1, y, 0));
        }
        parts.Add(new("cosmoteer.manipulator_beam_emitter", 0, -6, 0));
        parts.Add(new("cosmoteer.control_room_small", -2, -4, 0));
        parts.Add(new("cosmoteer.reactor_small", 2, -4, 0));
        parts.Add(new("cosmoteer.mining_laser_small", -2, -7, 0));
        parts.Add(new("cosmoteer.mining_laser_small", 2, -7, 0));
        parts.Add(new("cosmoteer.thruster_small", -3, -4, 2));
        parts.Add(new("cosmoteer.thruster_small", 4, -4, 2));
        parts.Add(new("cosmoteer.storage_2x2", -2, -2, 0));
        parts.Add(new("cosmoteer.storage_2x2", 2, -2, 0));
        parts.Add(new("cosmoteer.airlock", -3, -2, 3));
        parts.Add(new("cosmoteer.airlock", 4, -2, 1));
        parts.Add(new("cosmoteer.thruster_small", -4, -1, 1));
        parts.Add(new("cosmoteer.thruster_small", 4, -1, 3));
        parts.Add(new("cosmoteer.crew_quarters_med", -2, 0, 0));
        parts.Add(new("cosmoteer.crew_quarters_med", 2, 0, 0));
        parts.Add(new("cosmoteer.armor", -3, 0, 0));
        parts.Add(new("cosmoteer.armor", 4, 0, 0));
        for (int x = -2; x <= 3; x++) parts.Add(new("cosmoteer.thruster_med", x, 2, 0));
        return [.. parts];
    }

    static byte[]? _design; // static-state: process-lifetime serialized miner ship design cache

    /// <summary>The saved design, built once per process from the rules.</summary>
    internal static byte[] Design() => _design ??= ShipBuilder.DesignBytes(Layout, "Ore Tender", "miner", Decorate);

    /// <summary>
    /// Spec 1869: the roof pattern, vanilla decals in the three decal colors of the faction's paint (ShipDesigns.FactionPaint): light panels on the
    /// side rooms, mid-tone housings on the lasers, dark chevrons down the spine and caution diamonds on the cargo bays. Tile coordinates.
    /// </summary>
    static readonly ShipBuilder.DecalAt[] Decals =
    [
        new(1, "box", -2, -4, 2, 2), new(1, "box", -2, -2, 2, 2), new(1, "box", -2, 0, 2, 2),
        new(1, "box", 2, -4, 2, 2), new(1, "box", 2, -2, 2, 2), new(1, "box", 2, 0, 2, 2),
        new(0, "box", -2, -7, 2, 3), new(0, "box", 2, -7, 2, 3),
        new(2, "stripe_chevron", 0, -4, 2, 2), new(2, "stripe_chevron", 0, -2, 2, 2), new(2, "stripe_chevron", 0, 0, 2, 2),
        new(2, "shape_caution_diamond", -2, -2, 2, 2), new(2, "shape_caution_diamond", 2, -2, 2, 2),
    ];

    internal static void Decorate(Ship ship) => ShipBuilder.AddDecals(ship, Decals);

    /// <summary>
    /// Spec 1868: a full miner of the faction's civilians, with the miner AI. <paramref name="place"/> gets the miner's radius and gives its
    /// spot. Far from the players the game puts it into stasis like any other ship (vanilla SerializedStasisShip).
    /// </summary>
    internal static Ship Spawn(SimRoot sim, Rand rand, FactionRules faction, Func<float, Vector2> place, Direction facing)
    {
        var ship = ShipBuilder.Load(sim, rand, Design(), Strings.GetText("HotCargoMechanics/MinerName"), faction.CivilianPlayerIndex, Vector2.Zero, facing);
        Vector2 at = place(ship.WorldBoundingRadius);
        ship.WorldCenter = at;
        if (ShipDesigns.FactionPaint(faction.ID) is { } paint) ship.Metadata.SetPaintScheme(paint);
        ship.AI = new ShipAI(GameApp.Rules.ShipAIs[AiId], new AIParameters { ChanceToConsiderSurrenderingToPlayer = 0f });
        sim.Ships.Add(ship);
        Log.Info($"miner {ship.Metadata.PlainShipName} id={ship.UniqueID} player {faction.CivilianPlayerIndex} at {at} parts={ship.Parts.Count} " +
                 $"crew={ship.Crew.Assigned.Count}/{ship.Crew.TotalCrewCapacity}");
        return ship;
    }

    /// <summary>The faction of a station, live or in stasis. Null when the station has none.</summary>
    internal static FactionRules? StationFaction(SimRoot sim, ObjectID stationId)
    {
        int player = sim.Ships[stationId]?.Metadata.PlayerIndex
            ?? (sim.Stasis.FirstOrDefault(s => s.ReservedObjectID == stationId) as Cosmoteer.Simulation.Stasis.StasisShipSpawner)?.ObjectAllegiance
            ?? throw new InvalidOperationException($"station {stationId} is neither live nor in stasis");
        return FactionRules.GetFaction(player);
    }
}
