using Cosmoteer.Data;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Entry point of the Content area (spec 77): mission content as C# that the game compiles from the content folder of every enabled
/// mod. The load runs after the rules and the ship designs load.
/// </summary>
public static class ContentArea
{
    /// <summary>Raised after ContentRuntime.LoadAll completes in AfterRulesPatch, so ContentAutotest can register rule-driven fields.</summary>
    internal static event Action? AfterLoaded;

    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) => t.Stash.Validate(require));
        Run.Hooks.GameStarted += _ => ContentObjective.LastCreated = null;
        ContentAutotest.Register();
    }

    /// <summary>After the game applies the mods to its rules and after the ship designs (spec 2652), before anything reads the rules hash.</summary>
    [HarmonyPatch(typeof(Assets), nameof(Assets.ApplyPostLoadMods))]
    [HarmonyPriority(Priority.Low)]
    static class AfterRulesPatch
    {
        static void Postfix()
        {
            if (!Activation.IsModEnabled()) return;
            try
            {
                ContentRuntime.LoadAll();
                AfterLoaded?.Invoke();
            }
            catch (Exception ex)
            {
                ContentRuntime.Problems.Add($"error: loading the mission content failed: {ex.Message}");
                Errors.Report("content", $"loading the mission content failed: {ex.Message}", ex);
            }
        }
    }
}
