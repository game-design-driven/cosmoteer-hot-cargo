using System.Globalization;
using Cosmoteer.Localization;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Ui;

namespace HotCargo.Debt;

/// <summary>Entry point of the Debt area (spec 1400 to 1439). Mod.Boot calls Register after the Diplomacy area.</summary>
public static class DebtArea
{
    internal static string Text(string key) => Strings.GetText("HotCargoDebt/" + key);

    internal static string Format(string key, params object?[] args) => Strings.FormatText("HotCargoDebt/" + key, args);

    internal static void Chat(Run run, string xml) => Ui.UxKit.ChatLine(run.Game, xml);

    internal static void Center(Run run, string xml) => Ui.UxKit.CenterText(run.Game, xml);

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
        RegisterAutotest();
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

    static Run R() => Autotest.RequireRun();

    static SimRoot Sim() => R().Game.Sim;

    static Debt Mine() => R().State.Debt.OfPlayer(Autotest.ActingPlayerIndex).FirstOrDefault() ?? throw new InvalidOperationException("the acting player has no debt");

    static Debt First() => R().State.Debt.Debts.FirstOrDefault() ?? throw new InvalidOperationException("no debt");

    static Ship Ship(Cosmoteer.Game.ObjectID id) => Sim().Ships[id] ?? throw new InvalidOperationException($"no ship {id}");

    /// <summary>"loan": a station that offers a loan. "lender": a station of the first debt's lender. "collector": the first collector.</summary>
    static Ship Target(string kind) => kind switch
    {
        "loan" => Stations().FirstOrDefault(s => Lenders.OffersLoan(R(), s, Autotest.ActingPlayerIndex)) ?? throw new InvalidOperationException("no station offers a loan"),
        "lender" => Stations().FirstOrDefault(s => Lenders.DebtAt(R(), s, Autotest.ActingPlayerIndex) is not null) ?? throw new InvalidOperationException("no station of the lender"),
        "collector" => Ship((R().State.Debt.Collectors.FirstOrDefault() ?? throw new InvalidOperationException("no collector")).Ship),
        "helper" => Ship(R().State.Debt.Help?.Hailer ?? throw new InvalidOperationException("no helper asks for pay")),
        _ => throw new ArgumentException($"debt target '{kind}': loan, lender or collector"),
    };

    /// <summary>Operating stations, nearest to the acting ship first, lowest ID on a tie.</summary>
    static IEnumerable<Ship> Stations()
    {
        var at = Autotest.ActingShip(Sim())?.DetWorldCenter ?? default;
        return Cosmoteer.Ships.Special.SpaceStation.GetStations(Sim(), onlyOperating: true).Select(s => s.PhysicalShip).OfType<Ship>()
            .OrderBy(s => s.DetWorldCenter.DistanceSquaredTo(at)).ThenBy(s => s.UniqueID);
    }

    static long _marked; // static-state: autotest money baseline
    static float _heatMark = 1f; // static-state: autotest heat rate baseline
    static int _noticeMark; // static-state: autotest notice count baseline
    static string _looked = "loan"; // static-state: autotest comms page selector

    /// <summary>The comms page of the ship that debt_look named, as the dialogue tab gets it for the acting ship.</summary>
    static HailPage LookedPage()
    {
        var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
        var target = Target(_looked);
        return target.AI?.GetDialogueExchange(me) as HailPage ?? throw new InvalidOperationException($"{target.Metadata.PlainShipName} has no Hot Cargo page");
    }

    static bool IsDebtLine(Cosmoteer.Ships.AI.CommsModules.AIDialogueModule.DialogueButton b) =>
        b.Text == DebtArea.Text("LoanLine") || b.Text == DebtArea.Text("DebtLine") || b.Text == DebtArea.Text("Back");
    static string _oldFaction = ""; // static-state: autotest reputation baseline faction
    static int _oldRep; // static-state: autotest reputation baseline

    static IEnumerable<Cosmoteer.Modes.Career.Missions.Mission> CollectOffers() =>
        Missions.MissionArea.Offers(Sim()).Where(Core.Slots.Debt.Collect.Fills);

    static Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward CollectMoney() =>
        CollectOffers().SelectMany(m => m.Rewards).OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>().FirstOrDefault()
        ?? throw new InvalidOperationException("no collect offer with a money reward");

    static void RegisterAutotest()
    {
        Autotest.Fields["debt_count"] = () => R().State.Debt.Debts.Count;
        Autotest.Fields["debt_balance"] = () => First().Balance;
        Autotest.Fields["debt_principal"] = () => First().Principal;
        Autotest.Fields["debt_ratio"] = () => Lenders.Ratio(First());
        Autotest.Fields["debt_stage"] = () => (int)Lenders.StageOf(R(), First());
        Autotest.Fields["debt_wanted"] = () => Lenders.Wants(Sim(), First().Faction) ? 1 : 0;
        Autotest.Fields["debt_collectors"] = () => R().State.Debt.Collectors.Count;
        // Spec 1407: 1 when the first collector's comms page is the debt page alone (no other area claims its choices).
        // Spec 1416. debt_look loan|lender|collector names the ship that the debt_page_* fields read.
        Autotest.Commands["debt_look"] = arg => _looked = arg.Trim();
        // The lines that open or leave the debt page.
        Autotest.Fields["debt_page_line"] = () => LookedPage().Buttons.Count(b => IsDebtLine(b) && b.Text != DebtArea.Text("Back"));
        // Debt choices and rows on the page.
        Autotest.Fields["debt_page_debt_parts"] = () =>
            LookedPage() is { Shared.Domain: DebtChoiceDomain.Name } page ? page.Buttons.OfType<HailChoice>().Count() + page.Rows.Count : 0;
        // Lines of other areas and of the vanilla dialogue.
        Autotest.Fields["debt_page_other_lines"] = () => LookedPage() is var page && page.Shared?.Domain == DebtChoiceDomain.Name
            ? page.Buttons.Count(b => b is not HailChoice && !IsDebtLine(b))
            : page.Buttons.Count(b => !IsDebtLine(b));
        // debt_open_page / debt_close_page: like a click on the debt line or on Back of the looked-at ship.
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
        // Spec 1412: 1 when the heat panel shows no debt line (debt shows in the money tooltip, spec 1419).
        Autotest.Fields["debt_panel_clean"] = () => HeatPanel.ExtraText.Contains(Lenders.Name(First().Faction), StringComparison.Ordinal) ? 0 : 1;
        // Spec 1411: (money + held units × the Buyer price − the score) ÷ the debt. The debt factor when the score counts the debt.
        Autotest.Fields["debt_score_factor"] = () =>
        {
            var run = R();
            var players = new List<Cosmoteer.Game.PlayerState>();
            run.Game.GetHumanPlayerStates(players, deterministic: true);
            long plain = Journey.Buyer.Score(players.Sum(p => (long)p.Money), Run.Hooks.CountFleetTech(Sim()), Journey.Buyer.UnitPrice(run));
            return (double)(plain - run.State.Score) / run.State.Debt.Total;
        };
        // debt_set <DebtTunables field> <value>: changes a live tunable for this run.
        Autotest.Commands["debt_set"] = arg => Autotest.SetField(R().T.Debt, arg);
        // debt_goto loan|lender|collector: single player. Moves the player ship next to that ship.
        Autotest.Commands["debt_goto"] = arg =>
        {
            var target = Target(arg.Trim());
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            Autotest.Teleport(me, Autotest.ClearSpotNear(Sim(), target.DetWorldCenter, target.WorldBoundingRadius + me.WorldBoundingRadius + 60f, me.WorldBoundingRadius));
        };
        // debt_loan: takes the loan of the first station that offers one, as the acting player.
        Autotest.Commands["debt_loan"] = _ => R().Game.NetManager.EnqueueInput(DebtChoiceDomain.Pick(Target("loan"), DebtChoice.Loan, 0));
        // debt_pay lender|collector <credits|half|all>: pays at that ship, as the acting player.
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
        // debt_age <seconds>: the timers of every debt come that much closer (interest steps and the next collector).
        Autotest.Commands["debt_age"] = arg =>
        {
            double sec = double.Parse(arg, CultureInfo.InvariantCulture);
            foreach (var d in R().State.Debt.Debts) { d.NextInterestAt -= sec; d.NextCollectorAt -= sec; }
        };
        // debt_ratio <x>: sets the balance of the first debt to x × its principal.
        Autotest.Commands["debt_ratio"] = arg => First().Balance = (long)Math.Ceiling(First().Principal * double.Parse(arg, CultureInfo.InvariantCulture));
        // debt_unwant: the lender of the first debt stops wanting the players, as after a lost search.
        Autotest.Commands["debt_unwant"] = _ => ((Cosmoteer.Modes.Career.CareerSimModeManager)Sim().Mode).Wanted.RemoveFactionFromWanting(First().FactionId);
        // Money below 0 (spec 1417 to 1419). The fields read the acting player's first debt.
        Autotest.Fields["debt_mine"] = () => R().State.Debt.OfPlayer(Autotest.ActingPlayerIndex).Count();
        Autotest.Fields["debt_my_balance"] = () => Mine().Balance;
        Autotest.Fields["debt_my_money"] = () => R().Game.GetPlayerState(Autotest.ActingPlayerIndex, deterministic: true).Money;
        // 1 when the debt's lender is the controlling faction of this system (spec 1417).
        Autotest.Fields["debt_lender_owner"] = () => Sim().MapNode?.ControllingFaction?.ToString() == Mine().Faction ? 1 : 0;
        // Spec 1417: 1 when the acting player's first debt is at the credit limit of this tier.
        Autotest.Fields["debt_at_limit"] = () => Mine().Balance == Lenders.CreditLimit(R(), R().CurrentTier) ? 1 : 0;
        Autotest.Fields["debt_credit_left"] = () => Lenders.CreditLeft(R(), Sim(), Autotest.ActingPlayerIndex);
        // debt_prepurchase <amount>: the acting ship pre-purchases this much steel at the stations nearby and pays it, as a build order
        // does (MPUpdateShipInput, construction mode CrewResources). Single player.
        Autotest.Commands["debt_prepurchase"] = arg =>
        {
            var ship = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            int bought = ship.Resources.PrePurchaseBuyableResources(new Cosmoteer.Data.ID<Cosmoteer.Resources.ResourceRules>("steel"),
                int.Parse(arg, CultureInfo.InvariantCulture), out int cost);
            if (cost > 0) R().Game.GetPlayerState(ship.Metadata.PlayerIndex, deterministic: true).AddMoney(-cost);
            Log.Info($"AUTOTEST debt prepurchase: {bought} steel for {cost}");
        };
        // debt_limits: logs the credit limit of tiers 1 to 8 (the scale for the PR text).
        Autotest.Commands["debt_limits"] = _ => Log.Info("AUTOTEST debt limits: " + string.Join(", ", Enumerable.Range(1, 8).Select(t => $"tier {t} {Lenders.CreditLimit(R(), t):N0}")));
        // Spec 1425, 1426: debt_mark_pressure notes the time heat factor and the interest notices; the fields give the change since.
        Autotest.Commands["debt_mark_pressure"] = _ => { _heatMark = R().TimeHeatFactor(); _noticeMark = DebtTick.InterestNotices; };
        Autotest.Fields["debt_heat_ratio"] = () => R().TimeHeatFactor() / _heatMark;
        Autotest.Fields["debt_notices"] = () => DebtTick.InterestNotices - _noticeMark;
        Autotest.Fields["debt_hail_due"] = () => Mine().HailAt is null ? 0 : 1;
        Autotest.Fields["debt_overdraft_collectors"] = () => R().State.Debt.Collectors.Count(c => c.Overdraft);
        // The acting player's lenders whose name and balance the money tooltip shows.
        Autotest.Fields["debt_money_tip_lenders"] = () =>
        {
            string tip = MoneyTipLines(R());
            return R().State.Debt.OfPlayer(Autotest.ActingPlayerIndex).Count(d => tip.Contains(Lenders.Name(d.Faction), StringComparison.Ordinal)
                && tip.Contains(DebtMoney(d.Balance), StringComparison.Ordinal));
        };
        // debt_my_set <credits>: the acting player's first debt gets this principal and balance (sim; in co-op run it through "mp" or "as").
        Autotest.Commands["debt_my_set"] = arg => { var d = Mine(); d.Principal = d.Balance = long.Parse(arg, CultureInfo.InvariantCulture); };
        // debt_my_clear: the acting player's debts are paid off, as at a station.
        Autotest.Commands["debt_my_clear"] = _ =>
        {
            foreach (var d in R().State.Debt.OfPlayer(Autotest.ActingPlayerIndex).ToList()) DebtDeals.Reduce(R(), d, d.Balance);
        };
        // debt_owe <faction ID|other> <credits>: the acting player owes that faction this much more. "other": the first faction (by ID)
        // that the player owes nothing yet, a second lender for the tooltip.
        Autotest.Commands["debt_owe"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string faction = p[0] != "other" ? p[0] : Cosmoteer.GameApp.Rules.Factions.Select(f => f.ID.ToString()).Order(StringComparer.Ordinal)
                .First(id => R().State.Debt.Of(id, Autotest.ActingPlayerIndex) is null);
            DebtDeals.Owe(R(), faction, Autotest.ActingPlayerIndex, long.Parse(p[1], CultureInfo.InvariantCulture));
        };
        // debt_spend <credits>: the acting player's money goes down by this much, below 0 if it has less (any spend, spec 1417).
        Autotest.Commands["debt_spend"] = arg => R().Game.GetPlayerState(Autotest.ActingPlayerIndex, deterministic: true).AddMoney(-int.Parse(arg, CultureInfo.InvariantCulture));
        // Paid help (spec 1430 to 1436).
        Autotest.Fields["debt_help"] = () => R().State.Debt.Help is null ? 0 : 1;
        Autotest.Fields["debt_help_ships"] = () => R().State.Debt.Help?.Ships.Count ?? 0;
        Autotest.Fields["debt_help_helper_dmg"] = () => R().State.Debt.Help?.HelperDamage ?? -1;
        Autotest.Fields["debt_help_player_dmg"] = () => R().State.Debt.Help?.PlayerDamage ?? -1;
        Autotest.Fields["debt_help_asking"] = () => R().State.Debt.Help?.Hailer is null ? 0 : 1;
        Autotest.Fields["debt_help_hailed"] = () => R().State.Debt.Help?.Hailed == true ? 1 : 0;
        // debt_help_spawn: the system's controlling faction sends its helpers now, without a fight (sim; in co-op run it through "mp").
        Autotest.Commands["debt_help_spawn"] = _ =>
        {
            var id = Sim().MapNode?.ControllingFaction ?? throw new InvalidOperationException("this system has no controlling faction");
            DebtHelp.Come(R(), Sim(), Cosmoteer.GameApp.Rules.GetFactionRules(id), DebtHelp.Anchor(R(), Sim())?.DetWorldCenter ?? throw new InvalidOperationException("no human ships"));
        };
        // debt_help_share <helper damage> <player damage>: sets the damage counts (sim; in co-op run it through "mp").
        Autotest.Commands["debt_help_share"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var g = R().State.Debt.Help ?? throw new InvalidOperationException("no helpers");
            g.HelperDamage = long.Parse(p[0], CultureInfo.InvariantCulture);
            g.PlayerDamage = long.Parse(p[1], CultureInfo.InvariantCulture);
        };
        // debt_help_ask: the helpers ask for pay now, as after a quiet fight (sim; in co-op run it through "mp").
        Autotest.Commands["debt_help_ask"] = _ =>
        {
            var g = R().State.Debt.Help ?? throw new InvalidOperationException("no helpers");
            g.Hailer = g.Ships[0];
            g.LeaveAt = R().State.GameSeconds + R().T.Debt.HelpWaitSeconds;
        };
        // debt_help_answer pay|tab|claim: answers the helper's page as the acting player.
        Autotest.Commands["debt_help_answer"] = arg => R().Game.NetManager.EnqueueInput(DebtChoiceDomain.Pick(Target("helper"), arg.Trim() switch
        {
            "pay" => DebtChoice.HelpPay,
            "tab" => DebtChoice.HelpTab,
            "claim" => DebtChoice.HelpClaim,
            _ => throw new ArgumentException("debt_help_answer needs: pay | tab | claim"),
        }, 0));
        // debt_kill_enemies: removes every live enemy ship of the players, so the fight ends. In co-op run it through "mp".
        Autotest.Commands["debt_kill_enemies"] = _ =>
        {
            foreach (var ship in Sim().Ships.Where(sh => DebtHelp.IsEnemyOfPlayers(Sim(), sh)).ToList()) Sim().Ships.Remove(ship, dispose: true, handleLostShip: false);
        };
        // debt_help_on: the help trigger works in this test (it is off in tests by default). In co-op run it through "mp".
        Autotest.Commands["debt_help_on"] = _ => Autotest.RequireRun().Test.DebtHelpOnInTests = true;
        // debt_attack: single player. The acting ship attacks the nearest enemy of the players.
        Autotest.Commands["debt_attack"] = _ =>
        {
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            var target = Sim().Ships.Where(sh => DebtHelp.IsEnemyOfPlayers(Sim(), sh)).MinBy(sh => sh.DetWorldCenter.DistanceSquaredTo(me.DetWorldCenter))
                ?? throw new InvalidOperationException("no enemy of the players");
            Hunters.HunterOrders.Attack(me, target);
        };
        // debt_help_engage: single player. Each helper moves next to the nearest enemy of the players and attacks it. The helpers jump in
        // at a random side of the fleet, and the player ship can end the fight before they arrive; this keeps the hit check independent
        // of the system layout (spec 1432).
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
        // debt_mark_rep: notes the reputation of this system's controlling faction for debt_rep_drop.
        Autotest.Commands["debt_mark_rep"] = _ =>
        {
            var id = Sim().MapNode?.ControllingFaction ?? throw new InvalidOperationException("this system has no controlling faction");
            _oldFaction = id.ToString();
            _oldRep = R().Mode.GetFactionReputation(id);
        };
        // Debt missions (spec 1420 to 1422).
        Autotest.Fields["debt_collect_offers"] = () => CollectOffers().Count();
        Autotest.Fields["debt_collect_line"] = () => CollectMoney().GetRewardText(1f, R().Game)?.Contains(DebtArea.Text("PayoffLineTag"), StringComparison.Ordinal) == true ? 1 : 0;
        // The debt that the last debt_mark saw, minus the debt now, ÷ the collect offer's money: 1 when the payout went off the debt.
        Autotest.Fields["debt_drop_share"] = () => (double)(_marked - R().State.Debt.Total) / CollectMoney().GetScaledMoney(R().Game);
        Autotest.Commands["debt_mark"] = _ => _marked = R().State.Debt.Total;
        // debt_collect_pay: gives the money reward of the collect offer, the path that the vanilla payment input calls.
        Autotest.Commands["debt_collect_pay"] = _ => CollectMoney().GiveReward(R().Game);
        Autotest.Fields["debt_refinance_offers"] = () => Stations().Count(st => Lenders.Refinances(R(), st, Autotest.ActingPlayerIndex).Count > 0);
        Autotest.Fields["debt_rate"] = () => First().RateFactor;
        Autotest.Fields["debt_rep_drop"] = () => _oldRep - R().Mode.GetFactionReputation(new Cosmoteer.Data.ID<Cosmoteer.Factions.FactionRules>(_oldFaction));
        // debt_rehome: the first debt moves to a faction that is not the nearest station's and not the corporation's ally, so that
        // station can buy it (spec 1421). Notes the reputation of that faction for debt_rep_drop.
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
        // debt_open loan|lender|collector: opens the comms window to that ship on its dialogue tab (for screenshots). debt_close closes it.
        Autotest.Commands["debt_open"] = arg =>
        {
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            var window = new Cosmoteer.Modes.Career.Comms.CommWindow(R().Game, me, Target(arg.Trim()));
            R().Game.Gui.FloatingWindows.AddChild(window);
            // The window builds its tabs once it is in the GUI, so the dialogue tab exists from the next frame.
            Run.OnNextFrame(() => window._tabs.TabsListBox.SelectedWidget = window._dialogueTab ?? throw new InvalidOperationException("the ship has no dialogue tab"));
        };
        Autotest.Commands["debt_close"] = _ =>
        {
            foreach (var w in R().Game.Gui.FloatingWindows.Children.OfType<Cosmoteer.Modes.Career.Comms.CommWindow>().ToList()) Cosmoteer.Game.Gui.Extensions.Unparent(w);
        };
        // debt_page lender|collector|loan: logs the page text and rows of that ship's comms for the acting ship.
        Autotest.Commands["debt_page"] = arg =>
        {
            var target = Target(arg.Trim());
            var me = Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no acting ship");
            var page = CommsHail.Page(me, target, null) ?? throw new InvalidOperationException($"{target.Metadata.PlainShipName} has no page");
            Log.Info($"AUTOTEST debt page: text='{page.PrimaryDialogue}' rows={string.Join("|", page.Rows.Select(r => r.Text))} buttons={page.Buttons.Count}");
        };
    }
}
