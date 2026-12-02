using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation;
using Halfling.Geometry;

namespace HotCargo.Missions;

/// <summary>
/// An objective whose ship meets the players and waits for their "Ready" before it starts (spec 1850 to 1855).
/// <see cref="EscortHail"/> finds it by its ship and shows the question in that ship's comms.
/// </summary>
internal interface IMeetingEscort
{
    /// <summary>The ship, or null while the objective has none (a content track whose running step escorts nothing).</summary>
    ObjectiveTargetShip? Escort { get; }

    /// <summary>The ship waits for the players' answer.</summary>
    bool Waiting { get; }

    /// <summary>A player answered "Ready". Runs in the shared choice input, on every machine.</summary>
    void Depart(SimRoot sim, int playerIndex);

    /// <summary>Spec 1881 to 1884: the guard rule that runs after "Ready".</summary>
    EscortGuardState Guard { get; }

    /// <summary>Where the ship goes now (its stop, its destination, the miner's field or station), or null while it waits. For tests.</summary>
    Vector2? Way { get; }
}
