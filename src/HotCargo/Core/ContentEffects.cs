using Cosmoteer.Simulation;
using Halfling.Geometry;

namespace HotCargo.Core;

/// <summary>
/// Spec 2611, 2623: mechanics that other areas give the content runtime. An area sets its entry in Register; the content area calls it.
/// So the content area depends on no other area for its effects.
/// </summary>
internal static class ContentEffects
{
    /// <summary>Drops a crate of tech units at a place (the content effect TechCrate). The Tech area sets it.</summary>
    internal static Action<SimRoot, Vector2, int>? DropTech;

    /// <summary>The heat zone depth at a place, 0 outside every heat zone (spec 223). The Worlds area sets it.</summary>
    internal static Func<SimRoot, Vector2, float>? HeatDepth;

    /// <summary>
    /// Spec 2615: tags that C# code sets or reads and no rules spawner declares (the event carrier tag). An area adds its tags in Register;
    /// the generated game IDs (Game.Tags) include them.
    /// </summary>
    internal static readonly SortedSet<string> Tags = new(StringComparer.Ordinal);
}
