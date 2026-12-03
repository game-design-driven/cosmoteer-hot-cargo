using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.Dev;

/// <summary>
/// Entry point of HotCargo.Dev.dll. Mod.Boot invokes Boot dynamically at startup only when HotCargo.Dev.dll
/// sits next to HotCargo.dll (test slots, headless sim, CI). Player installs do not ship this assembly.
/// </summary>
public static class DevBootstrap
{
    static readonly Action[] Registrars =
    [
        Tech.TechAutotest.Register,
        Tech.VaultDesigns.Register,
        Journey.JourneyAutotest.Register,
        Hunters.HunterAutotest.Register,
        Missions.MissionAutotest.Register,
        Missions.PaceAutotest.Register,
        Missions.AggroAutotest.Register,
        Missions.MissionPayCheck.Register,
        Missions.Mechanics.MechanicsAutotest.Register,
        Tactics.TacticsAutotest.Register,
        Ai.AiAutotest.Register,
        Events.StationAttackAutotest.Register,
        Events.EventsAutotest.Register,
        Friendly.FriendlyAutotest.Register,
        Friendly.ScientistAutotest.Register,
        Chains.ChainsAutotest.Register,
        SharedChoice.SharedChoiceAutotest.Register,
        Contracts.ContractsAutotest.Register,
        Ux.UxAutotest.Register,
        Ux.BreakdownAutotest.Register,
        Worlds.WorldsAutotest.Register,
        Balance.BalanceAutotest.Register,
        ShipAi.ShipAiAutotest.Register,
        Autonomy.AutonomyAutotest.Register,
        Scavenge.ScavengeAutotest.Register,
        Scaling.ScalingAutotest.Register,
        RunModes.RunModesAutotest.Register,
        Factions.AllyPeaceAutotest.Register,
        Factions.FactionsAutotest.Register,
        TunablesMenu.TunablesMenuAutotest.Register,
        Relays.RelaysAutotest.Register,
        Debris.DebrisAutotest.Register,
        Breach.BreachAutotest.Register,
        Cut.CutAutotest.Register,
        Weld.WeldAutotest.Register,
        Thieves.ThievesAutotest.Register,
        Content.ContentAutotest.Register,
        Settle.SettleAutotest.Register,
        Diplomacy.DiplomacyAutotest.Register,
        Debt.DebtAutotest.Register,
        Pursuit.PursuitAutotest.Register,
        Storyteller.StorytellerAutotest.Register,
        Telemetry.TelemetryAutotest.Register,
        InvariantsAutotest.Register,
        VanillaGuardsAutotest.Register,
        Playthrough.Register,
        RunRecord.RunRecordAutotest.Register,
        Onboarding.OnboardingAutotest.Register,
    ];

    public static void Boot(Harmony harmony)
    {
        int patched = 0;
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(DevBootstrap).Assembly).Where(t => t.IsDefined(typeof(HarmonyPatch), false)))
        {
            string ns = type.Namespace ?? "";
            if (Mod.AreasOff.Contains(ns)) continue;
            try
            {
                harmony.CreateClassProcessor(type).Patch();
                patched++;
            }
            catch (Exception ex) { Errors.Report($"dev boot {type.FullName}", $"patch failed: {ex.Message}", ex); }
        }
        foreach (var register in Registrars)
        {
            string ns = register.Method.DeclaringType?.Namespace ?? "";
            if (Mod.AreasOff.Contains(ns)) continue;
            try { register(); }
            catch (Exception ex) { Errors.Report($"dev boot {register.Method.DeclaringType?.Name}", $"register failed: {ex.Message}", ex); }
        }
        Log.Info($"dev harness loaded ({patched} patch classes, {Registrars.Length} test modules)");
    }
}
