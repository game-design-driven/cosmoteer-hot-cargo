using Cosmoteer.Localization;
using HotCargo.Core;
using HotCargo.Ui;

namespace HotCargo.Debt;

/// <summary>Entry point of the Debt area (spec 1400 to 1439). Mod.Boot calls Register after the Diplomacy area.</summary>
public static class DebtArea
{
    internal static string Text(string key) => Strings.GetText("HotCargoDebt/" + key);

    internal static string Format(string key, params object?[] args) => Strings.FormatText("HotCargoDebt/" + key, args);

    internal static void Chat(Run run, string xml) => UxKit.ChatLine(run.Game, xml);

    internal static void Center(Run run, string xml) => UxKit.CenterText(run.Game, xml);

    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) => t.Debt.Validate(require));
        CommsHail.Providers.Add(DebtHailProvider.Instance);
        SharedChoice.SharedChoices.Register(DebtChoiceDomain.Instance);
        Run.Hooks.Tick += DebtTick.OnTick;
        Run.Hooks.SystemEntered += DebtTick.OnSystemEntered;
        var score = Run.Hooks.ScoreTerms;
        Run.Hooks.ScoreTerms = (run, b) =>
        {
            score(run, b);
            long debt = run.State.Debt.Total;
            b.Plus("ScoreDebt", -DebtModel.ScoreCut(debt, run.T.Debt.ScoreDebtFactor), debt.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
        };
        // Spec 1425: time heat rises a little faster while anyone in the crew owes money. Only the heat rate tooltip names it (spec 2582).
        var timeHeat = Run.Hooks.TimeHeatTerms;
        Run.Hooks.TimeHeatTerms = (run, b) =>
        {
            timeHeat(run, b);
            b.Times("Debt", run.State.Debt.Debts.Count > 0 ? run.T.Debt.DebtHeatFactor : 1f, hint: "HintPayDebt");
        };
        DebtAutotest.Register();
    }

    /// <summary>The name of a human player index, for chat lines. In co-op players can share an index; the first one names it.</summary>
    internal static string PlayerName(Run run, int player) =>
        run.Game.HumanPlayersByID.Where(kv => kv.Value == player).Select(kv => SharedChoice.SharedChoices.PlayerName(run, kv.Key)).FirstOrDefault()
        ?? SharedChoice.SharedChoices.Text("SomePlayer");

    /// <summary>A debt amount: the money icon and the number in the vanilla "bad" red, which the mod uses for debt and danger lines.</summary>
    internal static string DebtMoney(long credits) => $"<bad><img name='money' colored='true'/>{Math.Min(int.MaxValue, credits):N0}</bad>";

    /// <summary>
    /// Spec 1419: under the vanilla money tooltip, the local player's credit left with the overdraft lender, then each debt with its
    /// interest, the total, and what the stages mean.
    /// </summary>
    internal static string MoneyTipLines(Run run)
    {
        if (run.State.Result != RunResult.Running || run.Game.Sim is not { } sim) return "";
        int me = run.Game.LocalPlayerIndex; // determinism: money tooltip text for the local player only
        string credit = Format("MoneyTipCreditFmt", Cosmoteer.Extensions.ToXmlCostString((int)Math.Min(int.MaxValue, Lenders.CreditLeft(run, sim, me))),
            Lenders.Name(Lenders.OverdraftLender(run, sim, me)));
        var mine = run.State.Debt.OfPlayer(me).ToList();
        if (mine.Count == 0) return "\n\n" + credit;
        var t = run.T.Debt;
        var lines = mine.Select(d => Format("MoneyTipLineFmt", Lenders.Name(d.Faction), DebtMoney(d.Balance),
            (t.InterestRate * d.RateFactor * 100f).ToString("0.#"), (t.InterestSeconds / 60f).ToString("0.#")));
        return "\n\n" + credit + "\n\n" + Text("MoneyTipTitle") + "\n" + string.Join("\n", lines)
            + "\n" + Format("MoneyTipTotalFmt", DebtMoney(mine.Sum(d => d.Balance)))
            + "\n" + Format("MoneyTipStagesFmt", t.FirmRatio.ToString("0.#"), t.HostileRatio.ToString("0.#"));
    }
}
