using Halfling.Serialization;

namespace HotCargo.Core;

// Settle's parts of the shared Tunables and RunState.

public sealed partial class Tunables
{
    [Serialize(Optional = true)] public Settle.SettleTunables Settle = new();
}

public sealed partial class RunState
{
    /// <summary>Missions left behind whose news or late pay is still to come (spec 2703, 2704).</summary>
    [Serialize(Optional = true)] public Settle.SettleState Settle = new();
}
