using System.Globalization;
using HotCargo.Core;
using HotCargo.Ui;

namespace HotCargo.Contracts;

/// <summary>Entry point of the contract economy (spec 100 to 108). Logic is in ContractBook, UI in ContractsUi.</summary>
public static class ContractsArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) =>
        {
            var c = t.Contracts;
            require(c.FeeMin >= 0 && c.FeeMax >= c.FeeMin, "Contracts.FeeMin must be 0 or more and at most FeeMax");
            require(c.InformantChanceMin >= 0 && c.InformantChanceMax >= c.InformantChanceMin && c.InformantChanceMax <= 1, "Contracts.InformantChanceMin/Max must be 0 to 1, min at most max");
            require(c.InformantDelayMin >= 0 && c.InformantDelayMax >= c.InformantDelayMin, "Contracts.InformantDelayMin must be 0 or more and at most InformantDelayMax");
            require(c.MoneyRoundTo >= 1, "Contracts.MoneyRoundTo must be 1 or more");
            require(c.Metatypes.All(m => m.Metatype.Length > 0), "Contracts.Metatypes entries need a Metatype");
        });
        Run.Hooks.Tick += ContractBook.OnTick;
        var rateTerms = HeatPanel.HeatRateTerms;
        HeatPanel.HeatRateTerms = (run, b) =>
        {
            rateTerms(run, b);
            int open = ContractBook.Open(run).Count();
            b.Plus("Trail", ContractBook.TrailPerMinute(run, ContractBook.OpenWeight(run)),
                open.ToString(CultureInfo.InvariantCulture), "HintCloseContracts");
        };
        HeatPanel.ContractsLine = ContractsUi.HeatPanelLine;
        Overlay.ContractTrail = run =>
        {
            float open = ContractBook.OpenWeight(run);
            return (open, ContractBook.TrailPerMinute(run, open));
        };
        ContractsAutotest.Register();
    }
}
