using System.Globalization;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Comms;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Ships.Special;
using Cosmoteer.Simulation;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Tech;
using HotCargo.Ui;
using Halfling.Gui;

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
        RegisterAutotest();
    }

    static Mission? _picked; // static-state: autotest selected contract mission
    static long _markedValue; // static-state: autotest value baseline
    static int _markedMoney; // static-state: autotest money baseline
    static int _markedNotices; // static-state: autotest notice baseline
    static float _markedHeat; // static-state: autotest heat baseline
    static int _bonusGiven; // static-state: autotest diagnostic counter
    static int _rivalsAtStation; // static-state: autotest diagnostic count

    static Run R() => Autotest.RequireRun();
    static SimRoot Sim() => R().Game.Sim ?? throw new InvalidOperationException("no sim");
    static Mission Picked() => _picked ?? throw new InvalidOperationException("no contract picked; run contract_pick first");

    /// <summary>Test only: the offer that contract_pick chose, for UI tests and screenshots.</summary>
    internal static Mission? PickedForTests => _picked;

    /// <summary>Test only: the live station ship that offers the picked contract.</summary>
    internal static Cosmoteer.Ships.Ship PickedStationForTests() => StationOf(Picked());

    static Cosmoteer.Ships.Ship StationOf(Mission m) =>
        LiveStation(m) ?? throw new InvalidOperationException("the picked offer's station is not live; is the offer still there?");

    /// <summary>contract_pick stores: the mission is a goods delivery, and the human ships have room for the minimum amount of each good.</summary>
    static bool StoresGoods(SimRoot sim, Mission m)
    {
        var goods = new List<Events.HandOverObjective>();
        m.GetObjectives(goods);
        goods.RemoveAll(g => !g.Goods);
        return goods.Count > 0 && goods.All(g => Vaults.HumanShips(sim).Sum(s => s.Resources.GetRemainingCapacity(
            g.ResourceType ?? throw new InvalidOperationException("a goods delivery has no resource"), includeUntypedStorages: true, includeStored: true,
            includeCarried: true, includeOffShipCarried: false, includeAnticipatedDeliveries: true)) >= g.MinAmount);
    }

    static Cosmoteer.Ships.Ship? LiveStation(Mission m) =>
        SpaceStation.GetStations(Sim(), onlyOperating: false).FirstOrDefault(s => s.GetProvidedMissions()?.ContainsMission(m) == true).PhysicalShip;

    /// <summary>Moves the human ships in a row at <paramref name="gap"/> plus their own radius from a point. Test only.</summary>
    static void PlaceNear(SimRoot sim, Halfling.Geometry.Vector2 center, float gap)
    {
        foreach (var ship in sim.Ships.HumanPlayerSignificantShips.ToList())
        {
            Autotest.Teleport(ship, center + new Halfling.Geometry.Vector2(gap + ship.WorldBoundingRadius, 0));
            gap += 2 * ship.WorldBoundingRadius + 100f;
        }
    }

    static void RegisterAutotest()
    {
        // contract_pick <any|paid|free|flatheat|rival|informant|discreet|stores> [metatype]: picks the first station offer that matches,
        // (stores: a goods delivery whose minimum amount fits in the storage of the human ships),
        // saves its terms, and moves the players next to its station, so that the station ship is live for the accept input.
        Autotest.Commands["contract_pick"] = arg =>
        {
            var args = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string filter = args.Length > 0 ? args[0] : "any";
            string? metatype = args.Length > 1 ? args[1] : null;
            var run = R();
            var sim = Sim();
            // Operating stations first, then stations in stasis (not operating yet): one wakes when the players arrive, and the wait below
            // waits for that. Operating first keeps the picks of the scripts that do not need a station in stasis.
            var operating = SpaceStation.GetStations(sim, onlyOperating: true).Select(s => s.StationID).ToHashSet();
            foreach (MetaSpaceStation station in SpaceStation.GetStations(sim, onlyOperating: false)
                         .OrderBy(s => operating.Contains(s.StationID) ? 0 : 1).ThenBy(s => s.StationID))
            {
                if (station.GetProvidedMissions() is not { } list) continue;
                foreach (Mission m in list)
                {
                    if (metatype is not null && m.MetatypeID.ToString() != metatype) continue;
                    var t = ContractBook.Find(run, m);
                    if (t is null) continue;
                    bool match = filter switch
                    {
                        "any" => true,
                        "paid" => t.Fee > 0,
                        "free" => t.Fee == 0 && t.FlatHeat == 0 && t.RivalGroup.Length == 0,
                        "flatheat" => t.FlatHeat > 0,
                        "rival" => ContractBook.RivalsOf(run, sim, m).Count > 0,
                        "informant" => t.InformantChance > 0,
                        "discreet" => t.InformantChance == 0 && t.RivalGroup.Length == 0,
                        "stores" => StoresGoods(sim, m),
                        _ => throw new InvalidOperationException($"unknown filter '{filter}'"),
                    };
                    if (!match) continue;
                    _picked = m;
                    var center = station.DetWorldCenter;
                    // A station in stasis has no size yet: first a safe distance (300 stands in for its radius, as in chain_tostation),
                    // then, once it is live, close enough for comms.
                    PlaceNear(sim, center, 600f + (LiveStation(m)?.WorldBoundingRadius ?? 300f));
                    Log.Info($"AUTOTEST picked {m.MetatypeID} {m.MissionID}: fee={t.Fee} bonus={t.Bonus} flatHeat={t.FlatHeat} trail={t.TrailWeight} rival='{t.RivalGroup}' informant={t.InformantChance:0.00}");
                    // Co-op runs this inside the sim on every machine, and a second move from a frame would desync. One move is enough there.
                    if (run.IsMultiplayer) return;
                    Autotest.WaitFor(() => LiveStation(m) is not null, 15, "the picked station is live", () =>
                    {
                        PlaceNear(sim, center, LiveStation(m)!.WorldBoundingRadius + 50f);
                        Autotest.Wait(2);
                    });
                    return;
                }
            }
            // Why no offer matched: each offer of the metatype, the operating state of its station, and its terms.
            var why = ContractBook.Offers(sim).Where(o => metatype is null || o.Mission.MetatypeID.ToString() == metatype).Take(5)
                .Select(o => $"{o.Mission.MetatypeID} at {(o.Mission.SpawnedAt is { } at ? at.ShipID.ToString() : "no station")} "
                             + $"operating={SpaceStation.GetStations(sim, onlyOperating: true).Any(st => st.StationID == o.Mission.SpawnedAt?.ShipID)} "
                             + $"terms={(ContractBook.Find(run, o.Mission) is { } t ? $"fee {t.Fee}" : "none")}");
            throw new InvalidOperationException($"no station offer matches '{arg}'; candidates: {string.Join("; ", why)}");
        };
        // Accepts the picked offer through the game's own accept input, as the comms window does.
        Autotest.Commands["contract_accept"] = _ =>
        {
            var m = Picked();
            var ship = StationOf(m);
            _markedMoney = R().Game.LocalPlayerMoney; // determinism: autotest money mark for local player
            _markedNotices = ContractBook.RivalNotices;
            R().Game.NetManager.EnqueueInput(new CommMissionsTab.MPAcceptMissionInput(CommMissionsTab.MissionSourceType.Ship, ship, m));
            Autotest.Wait(2);
        };
        // contract_terms <fee|flatheat|informant|trail> <value>: changes the saved terms of the picked offer. Test setup only.
        Autotest.Commands["contract_terms"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            float v = float.Parse(parts[1], CultureInfo.InvariantCulture);
            var t = ContractBook.Find(R(), Picked()) ?? throw new InvalidOperationException("picked offer has no terms");
            switch (parts[0])
            {
                case "fee": t.Fee = (int)v; break;
                case "flatheat": t.FlatHeat = v; break;
                case "informant": t.InformantChance = v; break;
                case "trail": t.TrailWeight = v; break;
                default: throw new InvalidOperationException($"unknown term '{parts[0]}'");
            }
        };
        Autotest.Commands["contract_informant_delay"] = arg =>
        {
            float s = float.Parse(arg, CultureInfo.InvariantCulture);
            R().T.Contracts.InformantDelayMin = s;
            R().T.Contracts.InformantDelayMax = s;
        };
        // Adds money to the acting player (the sender of an "mp" command in co-op).
        // contract_set <ContractsTunables field> <value>: changes a live tunable for this run. Test only.
        Autotest.Commands["contract_set"] = arg => Autotest.SetField(R().T.Contracts, arg);
        Autotest.Commands["contract_money"] = arg => R().Game.GetPlayerState(Autotest.ActingPlayerIndex, deterministic: true).AddMoney(int.Parse(arg, CultureInfo.InvariantCulture));
        Autotest.Commands["money_mark"] = _ => _markedMoney = R().Game.LocalPlayerMoney; // determinism: autotest command records local player money
        Autotest.Commands["heat_mark"] = _ => _markedHeat = R().State.Heat;
        // Pairs the picked offer with the first other contract offer in this system, as the scan would. Test setup only.
        Autotest.Commands["contract_make_rival"] = _ =>
        {
            var run = R();
            var other = ContractBook.Offers(Sim()).Select(o => o.Mission).FirstOrDefault(o => o != Picked() && ContractBook.Find(run, o) is not null)
                ?? throw new InvalidOperationException("no second contract offer in this system");
            string group = $"test-{Picked().MissionID}";
            ContractBook.Find(run, Picked())!.RivalGroup = group;
            ContractBook.Find(run, other)!.RivalGroup = group;
        };
        // contract_rival_group <n>: puts the picked offer and n-1 other contract offers in one rival group, offers of other stations first.
        Autotest.Commands["contract_rival_group"] = arg =>
        {
            int n = int.Parse(arg, CultureInfo.InvariantCulture);
            var run = R();
            var sim = Sim();
            var offers = ContractBook.Offers(sim);
            var mine = offers.First(o => o.Mission == Picked()).List;
            MissionList simList = ((CareerSimModeManager)sim.Mode).SimGlobalAvailableMissions, gameList = run.Mode.GameGlobalAvailableMissions;
            var group = offers.Where(o => o.Mission != Picked() && ContractBook.Find(run, o.Mission) is not null)
                .OrderBy(o => o.List == mine ? 2 : o.List == simList || o.List == gameList ? 1 : 0)
                .Take(n - 1).Select(o => o.Mission).Append(Picked()).ToList();
            if (group.Count < n) throw new InvalidOperationException($"only {group.Count} contract offers in this system");
            foreach (var m in group) ContractBook.Find(run, m)!.RivalGroup = $"test-{Picked().MissionID}";
        };
        // contract_rival_check: every offer of the picked offer's rival group names every other offer of the group in its contract terms,
        // with "at <station>" when another station offers the rival. The shown lines have no raw tags.
        Autotest.Commands["contract_rival_check"] = _ =>
        {
            var run = R();
            var sim = Sim();
            string g = ContractBook.Find(run, Picked())?.RivalGroup ?? "";
            Autotest.Check(g.Length > 0, "the picked offer has a rival group");
            var group = ContractBook.Offers(sim).Where(o => ContractBook.Find(run, o.Mission)?.RivalGroup == g).ToList();
            var stations = SpaceStation.GetStations(sim, onlyOperating: false).Where(s => s.GetProvidedMissions() is not null)
                .ToDictionary(s => s.GetProvidedMissions()!, s => s.PhysicalShip?.Metadata.PlainShipName ?? s.Spawner?.ObjectName ?? "?");
            _rivalsAtStation = 0;
            foreach (var (m, list) in group)
            {
                var shown = ContractsUi.Lines(run, m).Select(l => MissionTitle.Plain(l.Text)).ToList();
                foreach (string line in shown) Autotest.Check(!line.Contains('<'), $"no raw tag in \"{line}\"");
                foreach (var (o, other) in group)
                {
                    if (o == m) continue;
                    bool elsewhere = other != list && stations.ContainsKey(other);
                    string want = elsewhere ? $"\"{MissionTitle.Plain(o)}\" at {stations[other]}" : $"\"{MissionTitle.Plain(o)}\"";
                    Autotest.Check(shown.Any(l => l.Contains(want)), $"{m.MetatypeID} {m.MissionID} names its rival as {want}");
                    if (elsewhere) _rivalsAtStation++;
                }
            }
            Log.Info($"AUTOTEST rival group {g}: {group.Count} offers, {_rivalsAtStation} rival lines name a station");
        };
        // contract_title_check: the picked offer's title has markup. The offer details title renders it, and the new mission banner shows it without tags.
        Autotest.Commands["contract_title_check"] = _ =>
        {
            var m = Picked();
            var game = R().Game;
            Autotest.Check(m.Name.Text.Contains('<'), $"the picked title has markup: {m.Name.Text}");
            var panel = new MissionsPanel.MissionInfoPanel(m);
            Autotest.Check(panel._name.TextRenderer.XmlFormatting, "the offer details title renders XML");
            ((CareerGameModeManager)game.Mode).DoNewMissionAnimation(m);
            string plain = MissionTitle.Plain(m).ToUpper();
            var banner = game.Gui.RootWidget.Children.OfType<Label>().Select(l => l.Text ?? "").FirstOrDefault(t => MissionTitle.Plain(t) == plain);
            Autotest.Check(banner is not null && !banner.Contains('<'), $"the new mission banner shows no tags: {banner}");
        };
        Autotest.Fields["contract_rivals_at_station"] = () => _rivalsAtStation;
        Autotest.Commands["value_mark"] = _ => _markedValue = R().TechValue();
        // Logs terms statistics of the saved offers in this system.
        Autotest.Commands["contract_stats"] = label =>
        {
            var run = R();
            var offers = ContractBook.Offers(Sim()).Select(o => ContractBook.Find(run, o.Mission)).OfType<ContractTerms>().ToList();
            Log.Info($"AUTOTEST CONTRACTS {label}: offers={offers.Count} paid={offers.Count(t => t.Fee > 0)} informant={offers.Count(t => t.InformantChance > 0)} " +
                     $"rivals={offers.Count(t => t.RivalGroup.Length > 0)} flatHeat={offers.Count(t => t.FlatHeat > 0)} open={ContractBook.OpenWeight(run)}");
        };

        // Offers that the scan did not see yet, with a rival group from their rules terms.
        Autotest.Fields["contract_unsaved_rivals"] = () =>
            ContractBook.Offers(Sim()).Count(o => ContractBook.Find(R(), o.Mission) is null && ContractBook.Preview(R(), o.Mission)?.RivalGroup is { Length: > 0 });
        Autotest.Fields["contract_offers"] = () => ContractBook.Offers(Sim()).Count(o => ContractBook.Find(R(), o.Mission) is not null);
        Autotest.Fields["contract_open"] = () => ContractBook.OpenWeight(R());
        Autotest.Fields["contract_trail"] = () => ContractBook.TrailPerMinute(R(), ContractBook.OpenWeight(R()));
        Autotest.Fields["contract_accepted"] = () => R().Mode.Missions.ContainsMission(Picked()) ? 1 : 0;
        Autotest.Fields["contract_fee"] = () => ContractBook.Find(R(), Picked())?.Fee ?? -1;
        Autotest.Fields["heat_change"] = () => R().State.Heat - _markedHeat;
        Autotest.Fields["contract_trail_heat"] = () => ContractBook.TrailHeatAdded;
        // Money change since contract_accept plus the saved fee: 0 when exactly the fee was paid.
        Autotest.Fields["contract_fee_diff"] = () => R().Game.LocalPlayerMoney - _markedMoney + (ContractBook.Find(R(), Picked())?.Fee ?? 0); // determinism: autotest field reads local player money
        Autotest.Fields["contract_money_change"] = () => R().Game.LocalPlayerMoney - _markedMoney; // determinism: autotest field reads local player money
        // Spec 103: 1 when the picked offer's accept button names its rival (the button text, as the comms tab shows it).
        Autotest.Fields["contract_accept_rival"] = () =>
            ContractBook.RivalsOf(R(), Sim(), Picked()) is [var (rival, _), ..] && ContractsUi.AcceptButtonPatch.State(Picked()).Text is { } text
                && text.Contains(MissionTitle.Plain(rival), StringComparison.Ordinal) ? 1 : 0;
        // Rival withdrawal notices (banner and chat) since the last contract_accept.
        Autotest.Fields["contract_rival_notices"] = () => ContractBook.RivalNotices - _markedNotices;
        Autotest.Fields["contract_rival_offered"] = () =>
        {
            string g = ContractBook.Find(R(), Picked())?.RivalGroup ?? "";
            return g.Length == 0 ? -1 : ContractBook.Offers(Sim()).Count(o => o.Mission != Picked() && ContractBook.Find(R(), o.Mission)?.RivalGroup == g);
        };
        Autotest.Fields["contract_bonus_payer"] = () => Picked().Rewards.OfType<ContractBonusReward>().Single().PayerIndex;
        Autotest.Fields["contract_bonus_payer_local"] = () => Picked().Rewards.OfType<ContractBonusReward>().Single().PayerIndex == R().Game.LocalPlayerIndex ? 1 : 0; // determinism: autotest field compares reward payer with local player
        Autotest.Fields["contract_bonus_given"] = () => _bonusGiven;
        // Gives the picked contract's bonus now, as completion would, and remembers money first (contract_money_change).
        Autotest.Commands["contract_give_bonus"] = _ =>
        {
            _markedMoney = R().Game.LocalPlayerMoney; // determinism: autotest command records local player money
            Picked().Rewards.OfType<ContractBonusReward>().Single().GiveReward(R().Game);
            _bonusGiven++;
        };
        Autotest.Fields["contract_has_bonus"] = () => Picked().Rewards.OfType<ContractBonusReward>().Sum(b => b.Money);
        Autotest.Fields["contract_informants_pending"] = () => R().State.Contracts.Informants.Count;
        Autotest.Fields["contract_soldout"] = () => R().State.Contracts.SoldOut.Contains(Picked().MissionID) ? 1 : 0;
        Autotest.Fields["contract_informant_warnings"] = () => ContractBook.InformantWarnings;
        Autotest.Fields["contract_panel_lines"] = () => ContractsUi.Lines(R(), Picked()).Count;
        Autotest.Fields["notoriety"] = () => R().State.Notoriety;
        Autotest.Fields["peaktier"] = () => R().State.PeakTier;
        Autotest.Fields["techvalue_change"] = () => R().TechValue() - _markedValue;
        // Tech value in fractions of the peak tier's ship value (spec 19).
        Autotest.Fields["techvalue_ship_fraction"] = () => R().TechValue() / (double)GameData.TierValueMaximum(R().State.PeakTier);
    }
}
