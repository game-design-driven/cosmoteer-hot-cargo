using Cosmoteer.Data;
using Cosmoteer.Factions;
using Halfling.Serialization;

namespace HotCargo.Settle;

/// <summary>One mission that the players left behind and that still has a consequence to come (spec 2703, 2704).</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class LeftMission
{
    /// <summary>The mission title as plain text, as the lines name it.</summary>
    [Serialize] public string Title = "";
    /// <summary>The client faction ID.</summary>
    [Serialize] public string Faction = "";
    [Serialize] public LeftKind Kind;
    /// <summary>The system where the mission was, for the news line.</summary>
    [Serialize(Optional = true)] public string System = "";
    /// <summary>Unpaid: the money that the mission showed (its rewards and the contract bonus), before the late pay share.</summary>
    [Serialize(Optional = true)] public int Reward;
    /// <summary>Guard and Job: the news comes at this RunState.GameSeconds.</summary>
    [Serialize(Optional = true)] public double NewsAt;
    /// <summary>Seeds the late pay roll: the mission ID as a number.</summary>
    [Serialize(Optional = true)] public ulong Seed;

    public ID<FactionRules> FactionId => new(Faction);
}

[ReflectiveSerialization(Explicit = true)]
public sealed class SettleState
{
    /// <summary>Left missions whose news or late pay is still to come, in the order they were left.</summary>
    [Serialize(Optional = true)] public List<LeftMission> Pending = new();
}
