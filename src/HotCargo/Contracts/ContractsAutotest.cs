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

namespace HotCargo.Contracts;

/// <summary>Autotest commands and fields for the Contracts area (spec 100 to 108).</summary>
internal static class ContractsAutotest
{
    static Mission? _picked;
    static long _markedValue;
    static int _markedMoney;
    static int _markedNotices;
    static float _markedHeat;
    static int _bonusGiven;

    static Run R() => Autotest.RequireRun();
    static SimRoot Sim() => R().Game.Sim ?? throw new InvalidOperationException("no sim");
    static Mission Picked() => _picked ?? throw new InvalidOperationException("no contract picked; run contract_pick first");

    /// <summary>Test only: the offer that contract_pick chose, for UI tests and screenshots.</summary>
    internal static Mission? PickedForTests => _picked;

    /// <summary>Test only: the live station ship that offers the picked contract.</summary>
    internal static Cosmoteer.Ships.Ship PickedStationForTests() => StationOf(Picked());

    static Cosmoteer.Ships.Ship StationOf(Mission m) =>
        LiveStation(m) ?? throw new InvalidOperationException("the picked offer's station is not live; is the offer still there?");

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

    static void PlaceNear(SimRoot sim, Halfling.Geometry.Vector2 center, float gap)
    {
        foreach (var ship in sim.Ships.HumanPlayerSignificantShips.ToList())
        {
            Autotest.Teleport(ship, center + new Halfling.Geometry.Vector2(gap + ship.WorldBoundingRadius, 0));
            gap += 2 * ship.WorldBoundingRadius + 100f;
        }
    }

    internal static void Register()
    {
        Autotest.Commands["contract_pick"] = arg =>
        {
            var args = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string filter = args.Length > 0 ? args[0] : "any";
            string? metatype = args.Length > 1 ? args[1] : null;
            var run = R();
            var sim = Sim();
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
                    PlaceNear(sim, center, 600f + (LiveStation(m)?.WorldBoundingRadius ?? 300f));
                    Log.Info($"AUTOTEST picked {m.MetatypeID} {m.MissionID}: fee={t.Fee} bonus={t.Bonus} flatHeat={t.FlatHeat} trail={t.TrailWeight} rival='{t.RivalGroup}' informant={t.InformantChance:0.00}");
                    if (run.IsMultiplayer) return;
                    Autotest.WaitFor(() => LiveStation(m) is not null, 15, "the picked station is live", () =>
                    {
                        PlaceNear(sim, center, LiveStation(m)!.WorldBoundingRadius + 50f);
                        Autotest.Wait(2);
                    });
                    return;
                }
            }
            var why = ContractBook.Offers(sim).Where(o => metatype is null || o.Mission.MetatypeID.ToString() == metatype).Take(5)
                .Select(o => $"{o.Mission.MetatypeID} at {(o.Mission.SpawnedAt is { } at ? at.ShipID.ToString() : "no station")} "
                             + $"operating={SpaceStation.GetStations(sim, onlyOperating: true).Any(st => st.StationID == o.Mission.SpawnedAt?.ShipID)} "
                             + $"terms={(ContractBook.Find(run, o.Mission) is { } t ? $"fee {t.Fee}" : "none")}");
            throw new InvalidOperationException($"no station offer matches '{arg}'; candidates: {string.Join("; ", why)}");
        };
        Autotest.Commands["contract_accept"] = _ =>
        {
            var m = Picked();
            var ship = StationOf(m);
            _markedMoney = R().Game.LocalPlayerMoney;
            _markedNotices = ContractBook.RivalNotices;
            R().Game.NetManager.EnqueueInput(new CommMissionsTab.MPAcceptMissionInput(CommMissionsTab.MissionSourceType.Ship, ship, m));
            Autotest.Wait(2);
        };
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
        Autotest.Commands["contract_set"] = arg => Autotest.SetField(R().T.Contracts, arg);
        Autotest.Commands["contract_money"] = arg => R().Game.GetPlayerState(Autotest.ActingPlayerIndex, deterministic: true).AddMoney(int.Parse(arg, CultureInfo.InvariantCulture));
        Autotest.Commands["money_mark"] = _ => _markedMoney = R().Game.LocalPlayerMoney;
        Autotest.Commands["heat_mark"] = _ => _markedHeat = R().State.Heat;
        Autotest.Commands["contract_make_rival"] = _ =>
        {
            var run = R();
            var other = ContractBook.Offers(Sim()).Select(o => o.Mission).FirstOrDefault(o => o != Picked() && ContractBook.Find(run, o) is not null)
                ?? throw new InvalidOperationException("no second contract offer in this system");
            string group = $"test-{Picked().MissionID}";
            ContractBook.Find(run, Picked())!.RivalGroup = group;
            ContractBook.Find(run, other)!.RivalGroup = group;
        };
        Autotest.Commands["value_mark"] = _ => _markedValue = R().TechValue();
        Autotest.Commands["contract_stats"] = label =>
        {
            var run = R();
            var offers = ContractBook.Offers(Sim()).Select(o => ContractBook.Find(run, o.Mission)).OfType<ContractTerms>().ToList();
            Log.Info($"AUTOTEST CONTRACTS {label}: offers={offers.Count} paid={offers.Count(t => t.Fee > 0)} informant={offers.Count(t => t.InformantChance > 0)} " +
                     $"rivals={offers.Count(t => t.RivalGroup.Length > 0)} flatHeat={offers.Count(t => t.FlatHeat > 0)} open={ContractBook.OpenWeight(run)}");
        };

        Autotest.Fields["contract_unsaved_rivals"] = () =>
            ContractBook.Offers(Sim()).Count(o => ContractBook.Find(R(), o.Mission) is null && ContractBook.Preview(R(), o.Mission)?.RivalGroup is { Length: > 0 });
        Autotest.Fields["contract_offers"] = () => ContractBook.Offers(Sim()).Count(o => ContractBook.Find(R(), o.Mission) is not null);
        Autotest.Fields["contract_open"] = () => ContractBook.OpenWeight(R());
        Autotest.Fields["contract_trail"] = () => ContractBook.TrailPerMinute(R(), ContractBook.OpenWeight(R()));
        Autotest.Fields["contract_accepted"] = () => R().Mode.Missions.ContainsMission(Picked()) ? 1 : 0;
        Autotest.Fields["contract_fee"] = () => ContractBook.Find(R(), Picked())?.Fee ?? -1;
        Autotest.Fields["heat_change"] = () => R().State.Heat - _markedHeat;
        Autotest.Fields["contract_trail_heat"] = () => ContractBook.TrailHeatAdded;
        Autotest.Fields["contract_fee_diff"] = () => R().Game.LocalPlayerMoney - _markedMoney + (ContractBook.Find(R(), Picked())?.Fee ?? 0);
        Autotest.Fields["contract_money_change"] = () => R().Game.LocalPlayerMoney - _markedMoney;
        Autotest.Fields["contract_accept_rival"] = () =>
            ContractBook.RivalsOf(R(), Sim(), Picked()) is [var (rival, _), ..] && ContractsUi.AcceptButtonPatch.State(Picked()).Text is { } text
                && text.Contains(MissionTitle.Plain(rival), StringComparison.Ordinal) ? 1 : 0;
        Autotest.Fields["contract_rival_notices"] = () => ContractBook.RivalNotices - _markedNotices;
        Autotest.Fields["contract_rival_offered"] = () =>
        {
            string g = ContractBook.Find(R(), Picked())?.RivalGroup ?? "";
            return g.Length == 0 ? -1 : ContractBook.Offers(Sim()).Count(o => o.Mission != Picked() && ContractBook.Find(R(), o.Mission)?.RivalGroup == g);
        };
        Autotest.Fields["contract_bonus_payer"] = () => Picked().Rewards.OfType<ContractBonusReward>().Single().PayerIndex;
        Autotest.Fields["contract_bonus_payer_local"] = () => Picked().Rewards.OfType<ContractBonusReward>().Single().PayerIndex == R().Game.LocalPlayerIndex ? 1 : 0;
        Autotest.Fields["contract_bonus_given"] = () => _bonusGiven;
        Autotest.Commands["contract_give_bonus"] = _ =>
        {
            _markedMoney = R().Game.LocalPlayerMoney;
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
        Autotest.Fields["techvalue_ship_fraction"] = () => R().TechValue() / (double)GameData.TierValueMaximum(R().State.PeakTier);
    }
}
