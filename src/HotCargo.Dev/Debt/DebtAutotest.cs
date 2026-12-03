using System.Globalization;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Ui;

namespace HotCargo.Debt;

/// <summary>Autotest commands and fields for the Debt area (spec 1400 to 1439).</summary>
internal static class DebtAutotest
{
    static long _marked;
    static float _heatMark = 1f;
    static int _noticeMark;
    static string _looked = "loan";
    static string _oldFaction = "";
    static int _oldRep;

    static Run R() => Autotest.RequireRun();
    static SimRoot Sim() => R().Game.Sim;
    static Debt Mine() => R().State.Debt.OfPlayer(Autotest.ActingPlayerIndex).FirstOrDefault() ?? throw new InvalidOperationException("the acting player has no debt");
    static Debt First() => R().State.Debt.Debts.FirstOrDefault() ?? throw new InvalidOperationException("no debt");
    static Ship Ship(Cosmoteer.Game.ObjectID id) => Sim().Ships[id] ?? throw new InvalidOperationException($"no ship {id}");

    static Ship Target(string kind) => kind switch
    {
        "loan" => Stations().FirstOrDefault(s => Lenders.OffersLoan(R(), s, Autotest.ActingPlayerIndex)) ?? throw new InvalidOperationException("no station offers a loan"),
        "lender" => Stations().FirstOrDefault(s => Lenders.DebtAt(R(), s, Autotest.ActingPlayerIndex) is not null) ?? throw new InvalidOperationException("no station of the lender"),
        "collector" => Ship((R().State.Debt.Collectors.FirstOrDefault() ?? throw new InvalidOperationException("no collector")).Ship),
        "helper" => Ship(R().State.Debt.Help?.Hailer ?? throw new InvalidOperationException("no helper asks for pay")),
        _ => throw new ArgumentException($"debt target '{kind}': loan, lender or collector"),
    };

    static IEnumerable<Ship> Stations()
    {
        var at = Autotest.ActingShip(Sim())?.DetWorldCenter ?? default;
        return Cosmoteer.Ships.Special.SpaceStation.GetStations(Sim(), onlyOperating: true).Select(s => s.PhysicalShip).OfType<Ship>()
            .OrderBy(s => s.DetWorldCenter.DistanceSquaredTo(at)).ThenBy(s => s.UniqueID);
    }

    static HailPage LookedPage()
    {
        var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
        var target = Target(_looked);
        return target.AI?.GetDialogueExchange(me) as HailPage ?? throw new InvalidOperationException($"{target.Metadata.PlainShipName} has no Hot Cargo page");
    }

    static bool IsDebtLine(Cosmoteer.Ships.AI.CommsModules.AIDialogueModule.DialogueButton b) =>
        b.Text == DebtArea.Text("LoanLine") || b.Text == DebtArea.Text("DebtLine") || b.Text == DebtArea.Text("Back");

    static IEnumerable<Cosmoteer.Modes.Career.Missions.Mission> CollectOffers() =>
        Missions.MissionArea.Offers(Sim()).Where(Slots.Debt.Collect.Fills);

    static Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward CollectMoney() =>
        CollectOffers().SelectMany(m => m.Rewards).OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>().FirstOrDefault()
        ?? throw new InvalidOperationException("no collect offer with a money reward");

    internal static void Register()
    {
        Autotest.Fields["debt_count"] = () => R().State.Debt.Debts.Count;
        Autotest.Fields["debt_balance"] = () => First().Balance;
        Autotest.Fields["debt_principal"] = () => First().Principal;
        Autotest.Fields["debt_ratio"] = () => Lenders.Ratio(First());
        Autotest.Fields["debt_stage"] = () => (int)Lenders.StageOf(R(), First());
        Autotest.Fields["debt_wanted"] = () => Lenders.Wants(Sim(), First().Faction) ? 1 : 0;
        Autotest.Fields["debt_collectors"] = () => R().State.Debt.Collectors.Count;
        Autotest.Commands["debt_look"] = arg => _looked = arg.Trim();
        Autotest.Fields["debt_page_line"] = () => LookedPage().Buttons.Count(b => IsDebtLine(b) && b.Text != DebtArea.Text("Back"));
        Autotest.Fields["debt_page_debt_parts"] = () =>
            LookedPage() is { Shared.Domain: DebtChoiceDomain.Name } page ? page.Buttons.OfType<HailChoice>().Count() + page.Rows.Count : 0;
        Autotest.Fields["debt_page_other_lines"] = () => LookedPage() is var page && page.Shared?.Domain == DebtChoiceDomain.Name
            ? page.Buttons.Count(b => b is not HailChoice && !IsDebtLine(b))
            : page.Buttons.Count(b => !IsDebtLine(b));
        Autotest.Commands["debt_open_page"] = _ => CommsHail.OpenOwnPage(Target(_looked), DebtHailProvider.Instance);
        Autotest.Commands["debt_close_page"] = _ => CommsHail.CloseOwnPage(Target(_looked));
        Autotest.Fields["debt_collector_page"] = () =>
        {
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            var page = CommsHail.Page(me, Target("collector"), null);
            return page?.Shared?.Domain == DebtChoiceDomain.Name && page.Rows.All(r => r.Key == "debtpay") ? 1 : 0;
        };
        Autotest.Fields["debt_hailed"] = () => R().State.Debt.Collectors.Count(c => c.Hailed);
        Autotest.Fields["debt_loan_stations"] = () => Stations().Count(s => Lenders.OffersLoan(R(), s, Autotest.ActingPlayerIndex));
        Autotest.Fields["debt_loan_credits"] = () => DebtDeals.LoanCredits(R());
        Autotest.Fields["debt_collector_in"] = () => First().NextCollectorAt - R().State.GameSeconds;
        Autotest.Fields["debt_panel_clean"] = () => HeatPanel.ExtraText.Contains(Lenders.Name(First().Faction), StringComparison.Ordinal) ? 0 : 1;
        Autotest.Fields["debt_score_factor"] = () =>
        {
            var run = R();
            var players = new List<Cosmoteer.Game.PlayerState>();
            run.Game.GetHumanPlayerStates(players, deterministic: true);
            long plain = Journey.Buyer.Score(players.Sum(p => (long)p.Money), Run.Hooks.CountFleetTech(Sim()), Journey.Buyer.UnitPrice(run));
            return (double)(plain - run.State.Score) / run.State.Debt.Total;
        };
        Autotest.Commands["debt_set"] = arg => Autotest.SetField(R().T.Debt, arg);
        Autotest.Commands["debt_goto"] = arg =>
        {
            var target = Target(arg.Trim());
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            Autotest.Teleport(me, Autotest.ClearSpotNear(Sim(), target.DetWorldCenter, target.WorldBoundingRadius + me.WorldBoundingRadius + 60f, me.WorldBoundingRadius));
        };
        Autotest.Commands["debt_loan"] = _ => R().Game.NetManager.EnqueueInput(DebtChoiceDomain.Pick(Target("loan"), DebtChoice.Loan, 0));
        Autotest.Commands["debt_pay"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int hundreds = p[1] switch
            {
                "all" => DebtModel.Hundreds(First().Balance),
                "half" => DebtModel.Hundreds(First().Balance / 2),
                _ => int.Parse(p[1], CultureInfo.InvariantCulture) / 100,
            };
            R().Game.NetManager.EnqueueInput(DebtChoiceDomain.Pick(Target(p[0]), DebtChoice.Pay, hundreds));
        };
        Autotest.Commands["debt_notnow"] = _ => R().Game.NetManager.EnqueueInput(DebtChoiceDomain.Pick(Target("collector"), DebtChoice.NotNow, 0));
        Autotest.Commands["debt_age"] = arg =>
        {
            double sec = double.Parse(arg, CultureInfo.InvariantCulture);
            foreach (var d in R().State.Debt.Debts) { d.NextInterestAt -= sec; d.NextCollectorAt -= sec; }
        };
        Autotest.Commands["debt_ratio"] = arg => First().Balance = (long)Math.Ceiling(First().Principal * double.Parse(arg, CultureInfo.InvariantCulture));
        Autotest.Commands["debt_unwant"] = _ => ((Cosmoteer.Modes.Career.CareerSimModeManager)Sim().Mode).Wanted.RemoveFactionFromWanting(First().FactionId);
        Autotest.Fields["debt_mine"] = () => R().State.Debt.OfPlayer(Autotest.ActingPlayerIndex).Count();
        Autotest.Fields["debt_my_balance"] = () => Mine().Balance;
        Autotest.Fields["debt_my_money"] = () => R().Game.GetPlayerState(Autotest.ActingPlayerIndex, deterministic: true).Money;
        Autotest.Fields["debt_lender_owner"] = () => Sim().MapNode?.ControllingFaction?.ToString() == Mine().Faction ? 1 : 0;
        Autotest.Fields["debt_at_limit"] = () => Mine().Balance == Lenders.CreditLimit(R(), R().CurrentTier) ? 1 : 0;
        Autotest.Fields["debt_credit_left"] = () => Lenders.CreditLeft(R(), Sim(), Autotest.ActingPlayerIndex);
        Autotest.Commands["debt_prepurchase"] = arg =>
        {
            var ship = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            int bought = ship.Resources.PrePurchaseBuyableResources(new Cosmoteer.Data.ID<Cosmoteer.Resources.ResourceRules>("steel"),
                int.Parse(arg, CultureInfo.InvariantCulture), out int cost);
            if (cost > 0) R().Game.GetPlayerState(ship.Metadata.PlayerIndex, deterministic: true).AddMoney(-cost);
            Log.Info($"AUTOTEST debt prepurchase: {bought} steel for {cost}");
        };
        Autotest.Commands["debt_limits"] = _ => Log.Info("AUTOTEST debt limits: " + string.Join(", ", Enumerable.Range(1, 8).Select(t => $"tier {t} {Lenders.CreditLimit(R(), t):N0}")));
        Autotest.Commands["debt_mark_pressure"] = _ => { _heatMark = R().TimeHeatFactor(); _noticeMark = DebtTick.InterestNotices; };
        Autotest.Fields["debt_heat_ratio"] = () => R().TimeHeatFactor() / _heatMark;
        Autotest.Fields["debt_notices"] = () => DebtTick.InterestNotices - _noticeMark;
        Autotest.Fields["debt_hail_due"] = () => Mine().HailAt is null ? 0 : 1;
        Autotest.Fields["debt_overdraft_collectors"] = () => R().State.Debt.Collectors.Count(c => c.Overdraft);
        Autotest.Fields["debt_money_tip_lenders"] = () =>
        {
            string tip = DebtArea.MoneyTipLines(R());
            return R().State.Debt.OfPlayer(Autotest.ActingPlayerIndex).Count(d => tip.Contains(Lenders.Name(d.Faction), StringComparison.Ordinal)
                && tip.Contains(DebtArea.DebtMoney(d.Balance), StringComparison.Ordinal));
        };
        Autotest.Commands["debt_my_set"] = arg => { var d = Mine(); d.Principal = d.Balance = long.Parse(arg, CultureInfo.InvariantCulture); };
        Autotest.Commands["debt_my_clear"] = _ =>
        {
            foreach (var d in R().State.Debt.OfPlayer(Autotest.ActingPlayerIndex).ToList()) DebtDeals.Reduce(R(), d, d.Balance);
        };
        Autotest.Commands["debt_owe"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string faction = p[0] != "other" ? p[0] : Cosmoteer.GameApp.Rules.Factions.Select(f => f.ID.ToString()).Order(StringComparer.Ordinal)
                .First(id => R().State.Debt.Of(id, Autotest.ActingPlayerIndex) is null);
            DebtDeals.Owe(R(), faction, Autotest.ActingPlayerIndex, long.Parse(p[1], CultureInfo.InvariantCulture));
        };
        Autotest.Commands["debt_spend"] = arg => R().Game.GetPlayerState(Autotest.ActingPlayerIndex, deterministic: true).AddMoney(-int.Parse(arg, CultureInfo.InvariantCulture));
        Autotest.Fields["debt_help"] = () => R().State.Debt.Help is null ? 0 : 1;
        Autotest.Fields["debt_help_ships"] = () => R().State.Debt.Help?.Ships.Count ?? 0;
        Autotest.Fields["debt_help_helper_dmg"] = () => R().State.Debt.Help?.HelperDamage ?? -1;
        Autotest.Fields["debt_help_player_dmg"] = () => R().State.Debt.Help?.PlayerDamage ?? -1;
        Autotest.Fields["debt_help_asking"] = () => R().State.Debt.Help?.Hailer is null ? 0 : 1;
        Autotest.Fields["debt_help_hailed"] = () => R().State.Debt.Help?.Hailed == true ? 1 : 0;
        Autotest.Commands["debt_help_spawn"] = _ =>
        {
            var id = Sim().MapNode?.ControllingFaction ?? throw new InvalidOperationException("this system has no controlling faction");
            DebtHelp.Come(R(), Sim(), Cosmoteer.GameApp.Rules.GetFactionRules(id), DebtHelp.Anchor(R(), Sim())?.DetWorldCenter ?? throw new InvalidOperationException("no human ships"));
        };
        Autotest.Commands["debt_help_share"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var g = R().State.Debt.Help ?? throw new InvalidOperationException("no helpers");
            g.HelperDamage = long.Parse(p[0], CultureInfo.InvariantCulture);
            g.PlayerDamage = long.Parse(p[1], CultureInfo.InvariantCulture);
        };
        Autotest.Commands["debt_help_ask"] = _ =>
        {
            var g = R().State.Debt.Help ?? throw new InvalidOperationException("no helpers");
            g.Hailer = g.Ships[0];
            g.LeaveAt = R().State.GameSeconds + R().T.Debt.HelpWaitSeconds;
        };
        Autotest.Commands["debt_help_answer"] = arg => R().Game.NetManager.EnqueueInput(DebtChoiceDomain.Pick(Target("helper"), arg.Trim() switch
        {
            "pay" => DebtChoice.HelpPay,
            "tab" => DebtChoice.HelpTab,
            "claim" => DebtChoice.HelpClaim,
            _ => throw new ArgumentException("debt_help_answer needs: pay | tab | claim"),
        }, 0));
        Autotest.Commands["debt_kill_enemies"] = _ =>
        {
            foreach (var ship in Sim().Ships.Where(sh => DebtHelp.IsEnemyOfPlayers(Sim(), sh)).ToList()) Sim().Ships.Remove(ship, dispose: true, handleLostShip: false);
        };
        Autotest.Commands["debt_help_on"] = _ => Autotest.RequireRun().Test.DebtHelpOnInTests = true;
        Autotest.Commands["debt_attack"] = _ =>
        {
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            var target = Sim().Ships.Where(sh => DebtHelp.IsEnemyOfPlayers(Sim(), sh)).MinBy(sh => sh.DetWorldCenter.DistanceSquaredTo(me.DetWorldCenter))
                ?? throw new InvalidOperationException("no enemy of the players");
            Hunters.HunterOrders.Attack(me, target);
        };
        Autotest.Commands["debt_help_engage"] = _ =>
        {
            var sim = Sim();
            var g = R().State.Debt.Help ?? throw new InvalidOperationException("no helpers");
            foreach (var id in g.Ships)
            {
                var helper = sim.Ships[id] ?? throw new InvalidOperationException($"helper {id} is not live");
                var target = sim.Ships.Where(sh => DebtHelp.IsEnemyOfPlayers(sim, sh)).MinBy(sh => sh.DetWorldCenter.DistanceSquaredTo(helper.DetWorldCenter))
                    ?? throw new InvalidOperationException("no enemy of the players");
                float radius = helper.DetWorldBoundingCircle.Radius;
                Autotest.Teleport(helper, Autotest.ClearSpotNear(sim, target.DetWorldCenter, target.DetWorldBoundingCircle.Radius + radius + 100f, radius, avoidHumanShips: true));
                Hunters.HunterOrders.Attack(helper, target);
            }
        };
        Autotest.Commands["debt_mark_rep"] = _ =>
        {
            var id = Sim().MapNode?.ControllingFaction ?? throw new InvalidOperationException("this system has no controlling faction");
            _oldFaction = id.ToString();
            _oldRep = R().Mode.GetFactionReputation(id);
        };
        Autotest.Fields["debt_collect_offers"] = () => CollectOffers().Count();
        Autotest.Fields["debt_collect_line"] = () => CollectMoney().GetRewardText(1f, R().Game)?.Contains(DebtArea.Text("PayoffLineTag"), StringComparison.Ordinal) == true ? 1 : 0;
        Autotest.Fields["debt_drop_share"] = () => (double)(_marked - R().State.Debt.Total) / CollectMoney().GetScaledMoney(R().Game);
        Autotest.Commands["debt_mark"] = _ => _marked = R().State.Debt.Total;
        Autotest.Commands["debt_collect_pay"] = _ => CollectMoney().GiveReward(R().Game);
        Autotest.Fields["debt_refinance_offers"] = () => Stations().Count(st => Lenders.Refinances(R(), st, Autotest.ActingPlayerIndex).Count > 0);
        Autotest.Fields["debt_rate"] = () => First().RateFactor;
        Autotest.Fields["debt_rep_drop"] = () => _oldRep - R().Mode.GetFactionReputation(new Cosmoteer.Data.ID<Cosmoteer.Factions.FactionRules>(_oldFaction));
        Autotest.Commands["debt_rehome"] = _ =>
        {
            var station = Stations().First();
            string here = Lenders.FactionOf(station)?.ID.ToString() ?? throw new InvalidOperationException("the nearest station has no faction");
            string ally = Factions.FactionsArea.Roles(R()).Ally.ID.ToString();
            var to = Cosmoteer.GameApp.Rules.Factions.Select(f => f.ID.ToString()).Where(id => id != here && id != ally).OrderBy(id => id, StringComparer.Ordinal).First();
            First().Faction = to;
            _oldFaction = to;
            _oldRep = R().Mode.GetFactionReputation(First().FactionId);
            Log.Info($"AUTOTEST debt moved to {to}; station {here}, ally {ally}");
        };
        Autotest.Commands["debt_refinance"] = _ =>
        {
            var station = Stations().FirstOrDefault(st => Lenders.Refinances(R(), st, Autotest.ActingPlayerIndex).Count > 0) ?? throw new InvalidOperationException("no station buys a debt");
            R().Game.NetManager.EnqueueInput(DebtChoiceDomain.Pick(station, DebtChoice.Refinance, R().State.Debt.Debts.IndexOf(Lenders.Refinances(R(), station, Autotest.ActingPlayerIndex)[0])));
        };
        Autotest.Commands["debt_open"] = arg =>
        {
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            var window = new Cosmoteer.Modes.Career.Comms.CommWindow(R().Game, me, Target(arg.Trim()));
            R().Game.Gui.FloatingWindows.AddChild(window);
            Run.OnNextFrame(() => window._tabs.TabsListBox.SelectedWidget = window._dialogueTab ?? throw new InvalidOperationException("the ship has no dialogue tab"));
        };
        Autotest.Commands["debt_close"] = _ =>
        {
            foreach (var w in R().Game.Gui.FloatingWindows.Children.OfType<Cosmoteer.Modes.Career.Comms.CommWindow>().ToList()) Cosmoteer.Game.Gui.Extensions.Unparent(w);
        };
        Autotest.Commands["debt_page"] = arg =>
        {
            var target = Target(arg.Trim());
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            var page = CommsHail.Page(me, target, null) ?? throw new InvalidOperationException($"{target.Metadata.PlainShipName} has no page");
            Log.Info($"AUTOTEST debt page: text='{page.PrimaryDialogue}' rows={string.Join("|", page.Rows.Select(r => r.Text))} buttons={page.Buttons.Count}");
        };
    }
}
