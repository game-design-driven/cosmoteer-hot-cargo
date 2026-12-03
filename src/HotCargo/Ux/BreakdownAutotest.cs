using Halfling.Gui;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Tech;
using HotCargo.Ui;

namespace HotCargo.Ux;

/// <summary>
/// Spec 2585: UX targets for the hovertip autotest command (heat rate, tech value, trade price).
/// Shared hover logic lives in <see cref="BreakdownHover"/>.
/// </summary>
static class BreakdownAutotest
{
    internal static void Register()
    {
        BreakdownHover.Register();
        // hovertip heatrate|techvalue: opens the breakdown tooltip of that heat panel line (spec 2582, 2583). Diplomacy adds its own
        // targets (dip_hovertip). Then: wait 1, expect hovertip_ok == 1.
        Autotest.Commands["hovertip"] = arg =>
        {
            var run = Autotest.RequireRun();
            HeatPanel Panel() => Walk(run.Game.Gui.RootWidget).OfType<HeatPanel>().FirstOrDefault(p => p.IsActive)
                ?? throw new InvalidOperationException("the player cannot see the heat panel");
            switch (arg.Trim())
            {
                // The rate that the sim adds: time heat and the contract trail (Run.OnTick, ContractBook.OnTick).
                case "heatrate":
                    BreakdownHover.Hover(Panel().StatusLabel, "heat rate", BreakdownUnit.HeatPerMinute, () =>
                    {
                        var r = Autotest.RequireRun();
                        return r.TimeHeatPerMinute(r.State.FleetTech) + Contracts.ContractBook.TrailPerMinute(r, Contracts.ContractBook.OpenWeight(r));
                    });
                    break;
                case "techvalue":
                    BreakdownHover.Hover(Panel().TechLabel, "tech value", BreakdownUnit.Credits, () => Autotest.RequireRun().TechValue());
                    break;
                // The trade tab price line of the open comms window (spec 2586). The patch scales each buy price by the markup.
                case "tradeprice":
                    var box = TradeHints.LastBox?.TryGetTarget(out var b) == true ? b : throw new InvalidOperationException("no trade tab opened");
                    var tab = TradeHints.Last?.TryGetTarget(out var t) == true ? t : throw new InvalidOperationException("no trade tab opened");
                    BreakdownHover.Hover(box.Children.OfType<Label>().Single(), "trade price", BreakdownUnit.Factor, () =>
                    {
                        var faction = Cosmoteer.Factions.FactionRules.GetFaction(tab.Callee.Metadata.PlayerIndex)
                            ?? throw new InvalidOperationException("the trade station has no faction");
                        return tab.SimMode.GameMode.GetCurrentReputationTitle(faction.ID).ResourceBuyCostFactor * Factions.FactionsArea.Markup(Autotest.RequireRun());
                    });
                    break;
                default: throw new InvalidOperationException("hovertip needs: heatrate | techvalue | tradeprice");
            }
        };
    }

    static IEnumerable<Widget> Walk(Widget w) => w.GetChainedWidgets(recursive: true).Prepend(w);
}
