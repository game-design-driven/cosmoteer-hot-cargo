using Cosmoteer.Ships;
using Cosmoteer.Ships.AI.StrategyModules;
using Halfling.Geometry;
using Halfling.Timing;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Hunters;

namespace HotCargo.Ai;

/// <summary>
/// Spec 1531. The vanilla flee module of trade ships starts and stops at the radar radius, so an enemy at the radar edge made the
/// ship flee, lose the contact, turn back and flee again. When vanilla stops a flee, this keeps it while an enemy is within the
/// stop radius × TraderFleeStopFactor: the ship holds its last flee move. The flee flag and FTL time are the module's saved state.
/// </summary>
[HarmonyPatch(typeof(AIFleeFromEnemiesModule), nameof(AIFleeFromEnemiesModule.OnAITick))]
static class TraderFleeHoldPatch
{
    static void Prefix(AIFleeFromEnemiesModule __instance, out (bool Fleeing, Time? FtlAt) __state) =>
        __state = (__instance._isFleeing, __instance._ftlAt);

    // First: the telemetry postfix on every OnAITick must see the final result.
    [HarmonyPriority(Priority.First)]
    static void Postfix(AIFleeFromEnemiesModule __instance, Ship ship, (bool Fleeing, Time? FtlAt) __state, ref bool __result)
    {
        if (__result || !__state.Fleeing || Run.Current is not { } run) return;
        try
        {
            // Vanilla stop radius: FleeStopRange, capped at the radar radius (the trade ship rules leave FleeStopRange unset).
            float radius = Math.Min(__instance.Rules.FleeStopRange, ship.Sensors.RadarRadius) * run.T.Tactics.TraderFleeStopFactor;
            if (!AnyEnemyWithin(ship, radius)) return;
            (__instance._isFleeing, __instance._ftlAt, __result) = (true, __state.FtlAt, true);
        }
        catch (Exception ex) { Errors.Report("trader flee hold", ex.Message, ex); }
    }

    /// <summary>The same enemy test as the vanilla module, in a larger circle.</summary>
    internal static bool AnyEnemyWithin(Ship ship, float radius)
    {
        var found = new List<Ship>();
        HunterOrders.Sim(ship).Ships.DetFindIntersectingWith(new Circle(ship.DetWorldCenter, radius), found, approximate: false, false);
        return found.Any(s => s != ship && s.IsSignificant && s.IsEnemiesWith(ship));
    }
}
