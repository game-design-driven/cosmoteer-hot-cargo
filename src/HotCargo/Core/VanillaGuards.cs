using Halfling.Geometry;
using Halfling.Pathfinding;
using HarmonyLib;

namespace HotCargo.Core;

/// <summary>
/// Guards against vanilla crashes that Hot Cargo features can reach (spec 17, Rules). Each guard has a narrow target, turns the
/// crash into a skipped call, and reports through Errors: an ERROR line that fails every test, and the overlay in play.
/// The cause is then still a bug to fix: the guard only keeps the game of the players alive.
/// </summary>
public static class VanillaGuards
{
    /// <summary>Calls that a guard skipped in this game session. For autotests.</summary>
    public static int Hits => _hits;
    static int _hits; // static-state: autotest diagnostic counter

    internal static void Register() => VanillaGuardsAutotest.Register();

    static void Hit(string what, string message)
    {
        // Crew jobs can run on worker threads of the sim (parallel fixed update buckets).
        Interlocked.Increment(ref _hits);
        if (Run.Current is { Test.VanillaGuardExpectHit: true } r) { r.Test.VanillaGuardExpectHit = false; Log.Info($"vanilla guard {what} skipped a call as the test expects: {message}"); return; }
        Errors.Report($"vanilla guard {what}", message);
    }

    /// <summary>
    /// Vanilla 0.30.5a: a grid search that starts outside the grid writes outside its arrays (OpenNodeQueue.Enqueue) and the game
    /// crashes with IndexOutOfRangeException. The crew path grid of a ship covers only its walkable tiles and a margin
    /// (PathManager.EnlargeToFit), so a crew job whose search origin (Job.GetSearchOrigin) is a tile far from them crashed the game
    /// (issue 346: a weld joint on armor). Every search of PathManager (crew, cells, parts) starts here. A start outside the grid
    /// reaches no cell, so the search returns nothing. Every co-op machine skips the same call.
    /// </summary>
    [HarmonyPatch]
    static class GridSearchStart
    {
        /// <summary>Both overloads put the start cells into the open queue the same way.</summary>
        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            var searches = AccessTools.GetDeclaredMethods(typeof(AStarGridPathfinder)).Where(m => m.Name == "FindAllNodeDistancePairs").ToList();
            if (searches.Count != 2 || searches.Any(m => m.GetParameters()[0].ParameterType != typeof(IntRect)))
                throw new MissingMethodException("AStarGridPathfinder.FindAllNodeDistancePairs changed: check the guard against the new game code");
            return searches;
        }

        static bool Prefix(AStarGridPathfinder __instance, IntRect start, ref IEnumerable<(IntVector2 Cell, float Distance)> __result)
        {
            var (width, height) = __instance._costs is { } costs ? (costs.Height, costs.Depth)
                : __instance._adjacency is { } adjacency ? (adjacency.Width, adjacency.Height)
                : throw new InvalidOperationException("the pathfinder has no grid");
            var grid = new IntRect(-__instance.XOffset, -__instance.YOffset, width, height);
            if (grid.Contains(in start)) return true;
            __result = [];
            // The callers, so the line names the job or the feature that asked.
            var callers = new System.Diagnostics.StackTrace(2, false).GetFrames().Take(8)
                .Select(f => f.GetMethod() is { } m ? $"{m.DeclaringType?.Name}.{m.Name}" : "?");
            Hit("grid search", $"a grid search starts at {start}, outside the grid {grid}; it finds nothing. Callers: {string.Join(" < ", callers)}");
            return false;
        }
    }

    /// <summary>
    /// Vanilla 0.30.5a: HomelessJob.GetDestination sends a homeless crew member on a ship to a random part of its crew path area
    /// (Rand.SelectElement of PathContiguityManager.SearchPartsFrom) when no airlock connects to it and the game does not cull it
    /// (SimModeManager.AllowCullHomelessCrew: human crew, and crew of other sides on a live ship). On a part with no crew path (armor,
    /// a thruster, or a part just built or changed) that list is empty, and Rand.Int32(0, -1) crashed the game (issue 350: crew of a
    /// hunter that the players took over). The guard sends the crew member to its own part: it waits there and asks again on the next
    /// update. It reads only the ship and draws no random number, so every co-op machine skips the same call.
    /// </summary>
    [HarmonyPatch(typeof(Cosmoteer.Ships.Crew.Jobs.HomelessJob), nameof(Cosmoteer.Ships.Crew.Jobs.HomelessJob.GetDestination))]
    static class HomelessDestination
    {
        static bool Prefix(Cosmoteer.Crew.CrewSoul crew, ref Cosmoteer.Crew.Destination __result)
        {
            // The same conditions as vanilla, in the same order. Any other case runs vanilla unchanged.
            if (crew.ShipCrew is not { CurrentPart: { Ship: { } ship } part } shipCrew || crew.Sim is not { } sim
                || Cosmoteer.Ships.Parts.Crew.Airlock.HasContiguousWith(part, shipCrew.CurrentCell)
                || sim.Mode.AllowCullHomelessCrew(crew) || ship.PathContiguity.SearchPartsFrom(part).Any())
                return true;
            __result = new Cosmoteer.Crew.Destination(part);
            Hit("homeless destination", $"homeless crew {crew.Name} of player {crew.PlayerIndex} on {ship.Metadata.PlainShipName} " +
                $"(player {ship.Metadata.PlayerIndex}) stands on {part.Rules.ID}, which has no crew path; it waits there");
            return false;
        }
    }
}
