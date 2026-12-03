using Cosmoteer.Generators.Simulation;
using Cosmoteer.Data;

namespace HotCargo.Core;

/// <summary>
/// Spec 36, 1893: raiders with this tag want the escort ship (Missions/ConvoyTargetPatch). Content tags its raider spawns with it, and C#
/// finds them by it.
/// </summary>
public static class EscortRaiders
{
    /// <summary>The tag name, for content: <c>Game.Tag(EscortRaiders.TagName)</c>.</summary>
    public const string TagName = "hc_escort_raider";

    /// <summary>The tag, for C#.</summary>
    public static readonly ID<SimObjectSpawner> Tag = new(TagName);
}
