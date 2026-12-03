using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Gui;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Cosmoteer.Simulation;
using Halfling.Random;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Missions;

namespace HotCargo.Debt;

/// <summary>Spec 1420 and 1422: missions that pay the debt instead of money, and the Collect a Debt job.</summary>
static class DebtMissions
{
    static readonly ID<Cosmoteer.Generators.Simulation.SimObjectSpawner> TradeStationTag = new("trade_station");
    const ulong PayoffSalt = 0x4445_4254_5041_59UL;
    /// <summary>Salt of the Collect a Debt spawn stream, from the system seed: the offer does not move the rest of the world.</summary>
    const ulong CollectSalt = 0x4445_4254_434F_4CUL;

    /// <summary>
    /// Spec 1420: this player's debt that a mission's money pays, or null when it pays this player money. The roll is a pure function
    /// of the mission ID; the Collect a Debt job always pays the debt.
    /// </summary>
    public static Debt? PaidDebt(Run run, Mission? mission, int player)
    {
        if (mission?.Faction is not { } faction || run.State.Result != RunResult.Running || run.State.Debt.Of(faction.ToString(), player) is not { } d) return null;
        bool pays = Slots.Debt.Collect.Fills(mission)
                    || new FastRand((uint)mission.MissionID, PayoffSalt).Single() < run.T.Debt.MissionPayoffChance;
        return pays ? d : null;
    }

    static Run? RunOf(GameRoot game) => Run.Current is { } run && run.Game == game ? run : null;

    /// <summary>Spec 1420: the payout takes the money off the debt; money above the balance pays as vanilla money.</summary>
    [HarmonyPatch(typeof(MoneyReward), nameof(MoneyReward.GiveReward))]
    static class Give
    {
        static bool Prefix(MoneyReward __instance, GameRoot game)
        {
            try
            {
                if (RunOf(game) is not { } run) return true;
                var players = run.Game.HumanPlayersIndexes.Order().ToList();
                if (!players.Any(p => PaidDebt(run, __instance._mission, p) is not null)) return true;
                // Each player's vanilla share goes off that player's own debt to the client (spec 1401); the rest pays as money.
                int each = __instance.GetAmountPerPlayer(game);
                foreach (int p in players)
                {
                    long money = each;
                    if (PaidDebt(run, __instance._mission, p) is { } d)
                    {
                        var (off, rest) = DebtModel.PayoffSplit(each, d.Balance);
                        DebtDeals.Reduce(run, d, off);
                        money = rest;
                        DebtArea.Chat(run, DebtArea.Format("PayoffFmt", DebtArea.DebtMoney(off), Lenders.Name(d.Faction)));
                        Log.Info($"debt: mission {__instance._mission.MissionID} paid {off} off player {p}'s {d.Faction} debt and {rest} as money");
                    }
                    if (money > 0) run.Game.GetPlayerState(p, deterministic: true).AddMoney((int)money);
                }
                return false;
            }
            catch (Exception ex)
            {
                Errors.Report("debt payoff", ex.Message, ex);
                return true;
            }
        }
    }

    /// <summary>Spec 1420: the money line reads "Debt −N to the lender" while the mission pays the debt.</summary>
    [HarmonyPatch(typeof(MoneyReward), nameof(MoneyReward.GetRewardText))]
    static class Text
    {
        static void Postfix(MoneyReward __instance, GameRoot game, ref string? __result)
        {
            if (__result is null || RunOf(game) is not { } run) return;
            try
            {
                if (PaidDebt(run, __instance._mission, run.Game.LocalPlayerIndex) is not { } d) return; // determinism: mission window payoff line for the local player only
                __result = $"<bad>{DebtArea.Format("PayoffLineFmt", __instance.GetScaledMoney(game).ToString("N0"), Lenders.Name(d.Faction))}</bad>";
            }
            catch (Exception ex) { Errors.Report("debt payoff line", ex.Message, ex); }
        }
    }

    /// <summary>
    /// Spec 1422: once in each system, a trade station of a lender offers Collect a Debt. Checked once a second of sim ticks, in a
    /// stable order (debts in list order, stations by ID).
    /// </summary>
    public static void Tick(Run run, SimRoot sim)
    {
        var s = run.State.Debt;
        if (!run.T.Debt.CollectEnabled || s.Debts.Count == 0 || sim.Tick % 60 != 0 || run.State.Result != RunResult.Running) return;
        var node = sim.NodeId();
        if (s.CollectSystems.Contains(node)) return;
        foreach (var d in s.Debts)
        {
            var station = Cosmoteer.Ships.Special.SpaceStation.GetStations(sim, onlyOperating: true).Select(st => st.PhysicalShip).OfType<Cosmoteer.Ships.Ship>()
                .Where(sh => sh.HasTag(TradeStationTag) && Lenders.FactionOf(sh)?.ID.ToString() == d.Faction).OrderBy(sh => sh.UniqueID).FirstOrDefault();
            if (station is null) continue;
            s.CollectSystems.Add(node);
            // The content mission (Offers.BoardSlot) offers at the nearest trade station: this one. Its faction is the station's, the lender.
            var rand = new FastRand(((CareerSimModeManager)sim.Mode).MapNodeData.RandomSeed, CollectSalt);
            if (!Slots.Debt.Collect.Start(sim, rand, station.DetWorldCenter))
                throw new InvalidOperationException($"debt: {station.Metadata.PlainShipName} could not offer Collect a Debt for {d.Faction}");
            Log.Info($"debt: {station.Metadata.PlainShipName} offers Collect a Debt for {d.Faction}");
            return;
        }
    }
}
