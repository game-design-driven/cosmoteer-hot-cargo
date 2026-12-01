using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Simulation;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Missions;

namespace HotCargo.Dev;

/// <summary>
/// Spec 1700: a single-player autotest world rolls no Hot Cargo board missions, unless its script has the line
/// "# missions: random". So a test that is not about missions does not depend on the mission odds of the release. Outside an
/// autotest, and in co-op sessions (a client runs another script), every gate stays open.
/// </summary>
static class TestWorld
{
    internal const string RandomMissionsLine = "# missions: random";

    /// <summary>Set by Autotest.Init from the script, before the first world generates.</summary>
    internal static bool RandomMissions;

    internal static bool MissionsOff(GameRoot? game) => Autotest.IsActive && !RandomMissions && game?.NetManager.IsMultiplayer != true;

    /// <summary>
    /// Takes each Hot Cargo mission group out of the sector generator while a system generates, and puts it back after. A group that
    /// is out draws nothing from the sim random stream, so adding or removing a mission group never moves the rest of a test world
    /// (spec 1700). A mission group is the nearest group around a HotCargo* mission spawner with a tag that starts with hc_group_ or
    /// hc_mech_ (the tags that the test commands find groups by); a mission spawner without one fails, so a new group keeps the rule.
    /// The groups go back after the generation, so the test commands that force a group still find it.
    /// </summary>
    [HarmonyPatch(typeof(CareerSimModeManager), nameof(CareerSimModeManager.InitSimRoot))]
    [HarmonyPriority(Priority.Last)]
    static class NoMissionsPatch
    {
        static readonly string[] GroupTagPrefixes = ["hc_group_", "hc_mech_"];

        static void Prefix(CareerSimModeManager __instance, out List<(SimObjectSpawner Parent, SimSpawner[] Original)>? __state)
        {
            List<(SimObjectSpawner, SimSpawner[])>? taken = null;
            Errors.Guard("test world", () => taken = TakeOut(__instance));
            __state = taken;
        }

        static List<(SimObjectSpawner Parent, SimSpawner[] Original)>? TakeOut(CareerSimModeManager mode)
        {
            if (!Activation.IsModEnabled() || !MissionsOff(mode.Sim.Game)) return null;
            var groups = new Dictionary<SimObjectSpawner, SimObjectSpawner>(ReferenceEqualityComparer.Instance);
            foreach (var top in mode.SectorType.SystemGenerator.Spawners.OfType<SimObjectSpawner>()) Collect(top, [], groups);
            var taken = new List<(SimObjectSpawner, SimSpawner[])>();
            foreach (var byParent in groups.GroupBy(g => g.Value, ReferenceEqualityComparer.Instance))
            {
                var parent = (SimObjectSpawner)byParent.Key!;
                var original = parent.SubSpawners!;
                var skip = byParent.Select(g => g.Key).ToHashSet(ReferenceEqualityComparer.Instance);
                parent.SubSpawners = [.. original.Where(s => !skip.Contains(s))];
                taken.Add((parent, original));
            }
            Log.Info($"test world: {groups.Count} Hot Cargo mission groups out of {mode.SectorType.ID} (no '{RandomMissionsLine}' line)");
            return taken;
        }

        /// <summary>The group to take out for each Hot Cargo mission spawner below a node, with the group that holds it.</summary>
        static void Collect(SimObjectSpawner node, List<SimObjectSpawner> path, Dictionary<SimObjectSpawner, SimObjectSpawner> groups)
        {
            path.Add(node);
            foreach (var s in node.SubSpawners ?? [])
            {
                if (s is MissionSpawner m && m.Metatype.ToString().StartsWith("HotCargo", StringComparison.Ordinal))
                {
                    int i = path.FindLastIndex(g => g.Tags?.Any(t => GroupTagPrefixes.Any(p => t.ToString().StartsWith(p, StringComparison.Ordinal))) == true);
                    if (i <= 0) throw new InvalidOperationException($"test world: the mission spawner {m.Metatype} has no group with an hc_group_ or hc_mech_ tag around it inside the sector generator");
                    groups.TryAdd(path[i], path[i - 1]);
                }
                if (s is SimObjectSpawner { SubSpawners: not null } g) Collect(g, path, groups);
            }
            path.RemoveAt(path.Count - 1);
        }

        /// <summary>Puts the groups back, also when the generation throws: the rules objects serve every later system.</summary>
        static void Finalizer(List<(SimObjectSpawner Parent, SimSpawner[] Original)>? __state)
        {
            foreach (var (parent, original) in __state ?? []) parent.SubSpawners = original;
        }
    }
}
