using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Halfling;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.Dev;

/// <summary>
/// Logs each desync that the game detects, in normal play too: the game then resyncs from the host.
/// The log line holds the Hot Cargo state of this machine, to compare with the other player's log.
/// It is an ERROR line, so an autotest with a desync fails.
/// </summary>
[HarmonyPatch(typeof(BaseMPManager), nameof(BaseMPManager.OnOutOfSyncRpc))]
static class DesyncLog
{
    static void Prefix(BaseMPManager __instance)
    {
        if (__instance._isOutOfSync) return;
        if (TestHarness.OnDesync?.Invoke(__instance) == true) return;
        var s = Run.Current?.State;
        var game = Run.Current?.Game ?? App.Director.States.OfType<GameRoot>().FirstOrDefault();
        int mpGames = TestHarness.MpGameNumber?.Invoke() ?? 0;
        Log.Error($"MP DESYNC at input tick {__instance._curInputTick}, game={mpGames} sim tick={game?.Sim.Tick} (host={__instance.IsHost}); the game resyncs from the host. " +
                  $"Hot Cargo state: heat={s?.Heat:0.000} stages={s?.StagesStarted} sector={s?.SectorIndex} tech={s?.FleetTech} result={s?.Result}");
    }
}
