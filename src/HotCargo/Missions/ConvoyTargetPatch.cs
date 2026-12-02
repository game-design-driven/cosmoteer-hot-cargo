using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Ships;
using Cosmoteer.Data;
using HarmonyLib;
using HotCargo.Ai;
using HotCargo.Core;

namespace HotCargo.Missions;

/// <summary>
/// Spec 36, 137. Vanilla AggroEnemies scores a target by its firepower, and CareerSimModeManager.ModifyAIAttackValue divides
/// the score of civilian ships by 10,000, so AI never picks an unarmed freighter while a warship is in sight.
/// Convoy raiders value the convoy freighter like a ship with MissionTunables.EscortRaiderFocus times their own firepower.
/// Hold-out wave ships value their objective's target the same way, with the profile's TargetFocus, and Claim Jumpers raiders value
/// their barge with ClaimJumpers.TargetFocus.
/// Vanilla then keeps the target until another scores TargetSwitchThresholdFactor (6) times higher, with distance to the power 1.5,
/// so a raider turns on a guard only when the guard is much closer than the target: in its path.
/// Leftover convoy raiders keep this after the mission ends. That is harmless: the freighter is then a normal civilian ship.
/// </summary>
[HarmonyPatch(typeof(CareerSimModeManager), nameof(CareerSimModeManager.ModifyAIAttackValue))]
static class ConvoyTargetPatch
{
    static readonly ID<SimObjectSpawner> RaiderTag = new("hc_escort_raider"), FreighterTag = new("hc_escort_ship");

    static void Postfix(Ship sourceShip, Ship targetShip, ref float value)
    {
        if (Run.Current is not { } run) return;
        try
        {
            // Spec 1893: the escorts that the mod spawns in code (the Blind Courier, the Ore Tender) have no tags.
            float focus = sourceShip.HasTag(RaiderTag) && (targetShip.HasTag(FreighterTag) || EscortHail.IsEscortShip(run, targetShip.UniqueID))
                ? MissionArea.TunablesFor(run.Game).EscortRaiderFocus
                : Math.Max(Math.Max(Mechanics.HoldOutObjective.FocusOn(run, sourceShip, targetShip), Mechanics.ClaimJumpersObjective.FocusOn(run, sourceShip, targetShip)),
                    WaveFocus(run, sourceShip, targetShip));
            if (focus > 0f) value = Math.Max(value, Firepower.Of(sourceShip) * focus);
        }
        catch (Exception ex) { Errors.Report("convoy raider target", ex.Message, ex); }
    }

    /// <summary>The highest focus that a mission in progress gives this wave ship on the target (IWaveFocus). Sim state only.</summary>
    static float WaveFocus(Run run, Ship wave, Ship target)
    {
        if (!wave.HasTag(IWaveFocus.Tag)) return 0f;
        float focus = 0f;
        foreach (var m in run.Mode.Missions)
            if (m.Completion == Cosmoteer.Modes.Career.Missions.CompletionState.InProgress)
                foreach (var job in m.Objectives.OfType<IWaveFocus>()) focus = Math.Max(focus, job.WaveFocus(run.Game, wave, target));
        return focus;
    }
}

/// <summary>Spec 36, 137: a mission whose wave ships want one target: the convoy raider rule with the mission's focus.</summary>
internal interface IWaveFocus
{
    /// <summary>Every wave ship with a focus carries this tag, so the AI target rule skips other ships at once.</summary>
    static readonly ID<SimObjectSpawner> Tag = new("hc_wave_focus");

    /// <summary>The focus of this wave ship on the target, as a factor of its firepower; 0 when the ship is no wave of the mission.</summary>
    float WaveFocus(Cosmoteer.Game.GameRoot game, Ship wave, Ship target);
}

/// <summary>
/// Spec 1885. Vanilla career AI attacks only ships within the radar of the human team (CareerSimModeManager.AllowAIToAttack), so raiders
/// never fired on an escort that no player saw, even live next to it. Raiders of an escort mission (convoy, chain and guard raids, Mining
/// Escort waves) may attack the escort of an accepted escort mission anywhere. Sim state only, so co-op stays in step.
/// </summary>
[HarmonyPatch(typeof(CareerSimModeManager), nameof(CareerSimModeManager.AllowAIToAttack))]
static class EscortRaiderAttackPatch
{
    static readonly ID<SimObjectSpawner>[] RaiderTags = [new("hc_escort_raider"), Mechanics.MiningEscortObjective.WaveTag];
    static readonly ID<SimObjectSpawner> FreighterTag = new("hc_escort_ship");

    static void Postfix(Ship sourceShip, Ship targetShip, ref bool __result)
    {
        if (__result || Run.Current is not { } run || !RaiderTags.Any(sourceShip.HasTag)) return;
        // Spec 2431: the Mayday victim carries the convoy freighter tag.
        try { __result = targetShip.HasTag(FreighterTag) || EscortHail.IsEscortShip(run, targetShip.UniqueID); }
        catch (Exception ex) { Errors.Report("escort raider attack", ex.Message, ex); }
    }
}
