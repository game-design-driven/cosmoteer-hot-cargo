using System.Runtime.CompilerServices;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career.Missions.Objectives;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2630: a content line on a vanilla defeat. The binding gives the vanilla objective the shared key <see cref="Key"/>
/// ("{content_line}"); the content objective registers the line of each such child, and this postfix fills the argument. So the game
/// keeps its count, danger and area, and the string table never changes.
/// </summary>
internal static class ContentVanillaLines
{
    internal const string Key = "HotCargoContent/Line";

    static readonly ConditionalWeakTable<Objective, Func<GameRoot, string>> Lines = [];

    internal static void Set(Objective vanilla, Func<GameRoot, string> line) => Lines.AddOrUpdate(vanilla, line);

    /// <summary>The content line of a vanilla child, or null when it has none (the hand-over runtime asks for its own line).</summary>
    internal static string? Line(Objective vanilla, GameRoot game) => Lines.TryGetValue(vanilla, out var line) ? line(game) : null;

    [HarmonyPatch(typeof(DefeatShipsObjective), nameof(DefeatShipsObjective.GetStringArgs))]
    static class ArgsPatch
    {
        static void Postfix(DefeatShipsObjective __instance, Dictionary<string, object?> args, GameRoot game)
        {
            if (Lines.TryGetValue(__instance, out var line)) Errors.Guard("content vanilla line", () => args["content_line"] = line(game));
        }
    }
}
