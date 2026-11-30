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
}
