using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Missions;

/// <summary>Sim state of the guard rule of one escort (spec 1881 to 1886). Saved with its objective, so a load and a co-op resync keep it.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class EscortGuardState
{
    /// <summary>Game seconds that the escort under way has been without a player ship near.</summary>
    [Serialize(Optional = true)] public double ExposedSeconds;
    /// <summary>This time alone already drew its raid.</summary>
    [Serialize(Optional = true)] public bool Raided;
    /// <summary>Player index of this escort's raiders. 0 until the first raid.</summary>
    [Serialize(Optional = true)] public int RaidAllegiance;
    /// <summary>Where the escort holds while no player ship is near. Null while it is guarded.</summary>
    [Serialize(Optional = true)] public Vector2? HoldAt;
    /// <summary>The last tick found a player ship near. Sim state, so the HUD line is the same on every machine.</summary>
    [Serialize(Optional = true)] public bool Guarded = true;
    /// <summary>Spec 1886: this escort's time alone before it is lost, from its rules (the spawner's LostSeconds). 0: Missions.EscortLostSeconds.</summary>
    [Serialize(Optional = true)] public float LostSeconds;
    /// <summary>Spec 1886: the warning ring that follows the escort while it is alone. Null while it is guarded.</summary>
    [Serialize(Optional = true)] public ObjectID? MarkerId;

    /// <summary>The time alone before the escort is lost: its own LostSeconds, else the tunable.</summary>
    public float LostAfter(MissionTunables t) => LostSeconds > 0f ? LostSeconds : t.EscortLostSeconds;
}
