using System.Runtime.CompilerServices;
using Cosmoteer.Game;
using Cosmoteer.Game.Gui;
using Cosmoteer.GalaxyMap;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Special;
using Cosmoteer.Simulation;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Hunters;
using HotCargo.Ui;

namespace HotCargo.Factions;

/// <summary>
/// Spec 650 and 653: relay jumps and jumps in combat. Vanilla has one way to change system: the ships fly to a Hyper-Jump Relay, spin
/// up their hyperdrives and pay hyperium (GameRoot.DoHumanPlayersFtlJump). Every jump removes a share of the heat: less when hunters are
/// near the relay at the jump start, more when none are.
/// </summary>
static class Jumps
{
    /// <summary>Per-run transient jump state (pending switch kind, charged kind, save-block wait, test override and start count).</summary>
    static readonly ConditionalWeakTable<Run, JumpState> States = new();

    static JumpState StateFor(Run run) => States.GetOrCreateValue(run);

    internal static void Register()
    {
        Run.Hooks.GameStarted += OnGameStarted;
        Run.Hooks.Tick += OnTick;
    }

    static void OnGameStarted(Run run) => StateFor(run).Reset();

    static void OnTick(Run run, SimRoot sim, double dt)
    {
        if (!States.TryGetValue(run, out var state)) return;
        var game = run.Game;
        if (!state.Tick(game.DestinationMapNode.Confirmed is not null, game.IsDoingNodeJump, game.IsGameSavingBlocked)) return;
        Errors.Guard("jump after save block", game.DoHumanPlayersFtlJump);
    }

    internal static JumpKind PendingKind(Run run) => States.TryGetValue(run, out var state) ? state.PendingKind : JumpKind.View;

    /// <summary>Tests: the kind of the next JumpToNode call for this run, for jumps without the FTL animation.</summary>
    internal static void SetTestOverride(Run run, JumpKind kind) => StateFor(run).TestOverride = kind;

    /// <summary>Jumps that started (the vanilla jump ran past its save check) in this run. For tests.</summary>
    internal static int JumpStarts(Run run) => States.TryGetValue(run, out var state) ? state.JumpStarts : 0;

    /// <summary>Spec 650: hunters (live or in stasis) within RelayWatchRadius of the relay that leads toward the destination.</summary>
    internal static int HuntersNearRelay(Run run, SimRoot sim, MapNode destination)
    {
        if (run.Game.Map.Nodes.GetFirstNodeInPathTo(destination, requireJumpable: true) is not { } first) return 0;
        if (FtlGate.GetGateForDestination(sim, first) is not { } gate) return 0;
        var at = gate.DetWorldCenter;
        float r = run.T.Factions.RelayWatchRadius;
        return SimQueries.TaggedShips(sim, HunterSpawner.HunterTag).Count(h => h.Location.DistanceTo(at) <= r);
    }

    /// <summary>Spec 650: the kind of a jump to the destination if it started now. Sim state only.</summary>
    internal static JumpKind KindNow(Run run, SimRoot sim, MapNode destination) =>
        HuntersNearRelay(run, sim, destination) > 0 ? JumpKind.RelayWatched : JumpKind.RelayClear;

    /// <summary>
    /// Spec 653: vanilla drops a jump while game saving is blocked (multi-step explosions, self-destructing parts, jump-in invulnerability),
    /// and greys out ENGAGE. In a fight that is most of the time. Here the jump waits in Run.Hooks.Tick until the block clears,
    /// and the fight goes on meanwhile. The jump kind is fixed when the jump really starts.
    /// </summary>
    [HarmonyPatch(typeof(GameRoot), nameof(GameRoot.DoHumanPlayersFtlJump))]
    static class ChargePatch
    {
        static bool Prefix(GameRoot __instance)
        {
            if (Run.Current is not { } run || run.Game != __instance || run.State.Result != RunResult.Running
                || __instance.DestinationMapNode.Confirmed is not { } dest || __instance.IsDoingNodeJump) return true;
            var state = StateFor(run);
            switch (state.OnCharge(__instance.IsGameSavingBlocked, () => KindNow(run, __instance.Sim, dest)))
            {
                case JumpChargeResult.WaitStarted:
                    Log.Info("jump waits for the save block to clear (combat effects)");
                    return false;
                case JumpChargeResult.AlreadyWaiting:
                    return false;
                default:
                    Log.Info($"jump starts to {dest.Name}: {state.Charged}");
                    return true;
            }
        }
    }

    /// <summary>Only DoHumanPlayersFtlJump passes doFtlAnimation = true. A false call is a view switch (MPJumpToNodeInput) or a test jump.</summary>
    [HarmonyPatch(typeof(GameRoot), nameof(GameRoot.JumpToNode))]
    static class SwitchPatch
    {
        static void Prefix(GameRoot __instance, MapNode node, bool doFtlAnimation, List<Ship>? shipsToJump)
        {
            if (Run.Current is not { } run || run.Game != __instance || node == __instance.CurrentMapNode) return;
            var kind = StateFor(run).OnSwitch(doFtlAnimation, () => KindNow(run, __instance.Sim, node));
            Journey.Lockdown.OnSwitch(run, node);
            Log.Info($"jump to {node.Name}: {kind}, {shipsToJump?.Count ?? 0} ships");
        }
    }

    [HarmonyPatch(typeof(FtlJumpGui), "OnUpdatingUIState")]
    static class GuiUpdatePatch
    {
        static void Postfix(FtlJumpGui __instance)
        {
            if (!__instance.SelfActive || Run.Current is not { } run || run.Game != __instance.Game || run.State.Result != RunResult.Running) return;
            UxKit.Guard("jump window", () =>
            {
                var game = __instance.Game;
                // Spec 653: ENGAGE stays active while game saving is blocked. The jump waits for the block in ChargePatch.
                var ready = game.Sim.Ships.LocalPlayerSignificantShips.Where(s => s.Ftl.IsReadyToJump).ToList();
                if (game.DestinationMapNode.Confirmed is { } dest)
                {
                    game.Map.GetTotalFtlJumpFuelCost(ready, dest, out bool canAfford, out _);
                    __instance._jumpBtn.SelfInputActive = canAfford && !game.PlayersReadyToJump.Contains(game.NetManager.LocalPlayerID) // determinism: jump button UI state for the local player only
                        && game.Sim.Ships.HumanPlayerSignificantShips.Any(s => s.Ftl.IsReadyToJump);
                }
            });
        }
    }
}
