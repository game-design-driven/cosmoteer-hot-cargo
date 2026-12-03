using Halfling.Geometry;

namespace HotCargo.Core;

/// <summary>Autotest commands and fields for Core.VanillaGuards.</summary>
internal static class VanillaGuardsAutotest
{
    internal static void Register()
    {
        Dev.Autotest.Fields["vanilla_guard_hits"] = () => VanillaGuards.Hits;
        // vg_search_outside: searches for crew of the first player ship from a tile far outside its crew path grid, as a job with
        // a bad search origin does. Without the guard the game crashes.
        Dev.Autotest.Commands["vg_search_outside"] = _ =>
        {
            var run = Dev.Autotest.RequireRun();
            var ship = run.Game.Sim.Ships.HumanPlayerShips.OrderBy(s => s.UniqueID).First();
            run.Test.VanillaGuardExpectHit = true;
            int found = ship.Paths.SearchCrewFrom(new IntRect(5000, 5000, 1, 1), useTraffic: true).Count();
            if (found != 0) throw new InvalidOperationException($"the search found {found} crew");
        };
        // vg_homeless_pathless: one crew member of the first player ship loses its home ship, takes a side that is not human and
        // stands on a part with no crew path (armor, a thruster), as crew of a hunter that the players took over did (issue 350). Then
        // the homeless job asks for its next destination, and the invariant homeless_crew runs. Without the guard the game crashes.
        // The crew member then gets its home, side and place back.
        Dev.Autotest.Commands["vg_homeless_pathless"] = _ =>
        {
            var run = Dev.Autotest.RequireRun();
            var sim = run.Game.Sim;
            var ship = sim.Ships.HumanPlayerShips.OrderBy(s => s.UniqueID).First();
            var part = ship.Parts.OrderBy(p => p.Location.Y).ThenBy(p => p.Location.X).FirstOrDefault(p => p.ContiguousPathSets is not { Count: > 0 })
                ?? throw new InvalidOperationException($"{ship.Metadata.PlainShipName} has no part without a crew path");
            var crew = ship.Crew.OnShipAssigned.OrderBy(c => c.Soul.UniqueID).FirstOrDefault()
                ?? throw new InvalidOperationException($"{ship.Metadata.PlainShipName} has no crew aboard");
            var (soul, place, side) = (crew.Soul, crew.Location, crew.Soul.PlayerIndex);
            ship.Crew.UnassignCrew(soul, killed: false);
            soul.PlayerIndex = Cosmoteer.PlayerIndexes.Neutral;
            crew.SetLocation(part.LocalCenter, lerpFromPrevious: false, queueGeometryRefresh: true, clearPath: true);
            crew.UpdateCurrentPart();
            try
            {
                if (crew.CurrentPart != part) throw new InvalidOperationException($"the crew member stands on {crew.CurrentPart?.Rules.ID}, not on {part.Rules.ID}");
                run.Test.VanillaGuardExpectHit = true;
                var to = sim.Crew.HomelessJob.GetDestination(soul);
                if (run.Test.VanillaGuardExpectHit) throw new InvalidOperationException("the guard did not skip the call");
                if (to.Part != part) throw new InvalidOperationException($"the guard sent the crew member to {to.Part?.Rules.ID}, not to its own part");
                Dev.Invariants.HomelessCrew(sim);
            }
            finally
            {
                soul.PlayerIndex = side;
                ship.Crew.AssignCrew(soul);
                crew.SetLocation(place, lerpFromPrevious: false, queueGeometryRefresh: true, clearPath: true);
                crew.UpdateCurrentPart();
            }
        };
    }
}
