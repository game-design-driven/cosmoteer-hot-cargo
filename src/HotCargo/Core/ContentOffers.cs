using Cosmoteer.Ships;
using Cosmoteer.Simulation;

namespace HotCargo.Core;

/// <summary>Spec 2626: the C# triggers of content offers. The content load sets them; the area that owns the trigger calls them.</summary>
internal static class ContentOffers
{
    /// <summary>
    /// Offers.StationVisit (spec 85): the first trade station that a human ship comes near in a system, once per run, rolls each station-visit
    /// offer and offers the hits at that station. With always, no roll (tests). Sim logic. The Events area calls it.
    /// </summary>
    internal static Action<Run, SimRoot, Ship, bool>? StationVisited;
}
