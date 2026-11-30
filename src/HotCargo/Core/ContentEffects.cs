using Cosmoteer.Simulation;
using Halfling.Geometry;

namespace HotCargo.Core;

/// <summary>
/// Spec 2611, 2623: mechanics that other areas give the content runtime. An area sets its entry in Register; the content area calls it.
/// So the content area depends on no other area for its effects.
/// </summary>
internal static class ContentEffects
{
    /// <summary>
    /// Adds tech units to the human ships (vaults first, then normal storage, spec 1543) and drops what finds no room next to <c>near</c>.
    /// Returns the units that went aboard. The Tech area sets it.
    /// </summary>
    internal static Func<SimRoot, Vector2, int, int>? GiveTech;

    /// <summary>
    /// Spec 2615: tags that C# code sets or reads and no rules spawner declares (the event carrier tag). An area adds its tags in Register;
    /// the generated game IDs (Game.Tags) include them.
    /// </summary>
    internal static readonly SortedSet<string> Tags = new(StringComparer.Ordinal);
}
