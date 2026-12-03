using System.Globalization;
using Cosmoteer.Factions;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Ships.Special;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Settle;

/// <summary>Autotest commands and fields for the Settle area (spec 2700 to 2719).</summary>
internal static class SettleAutotest
{
    internal static void Register()
    {
        static Run R() => Autotest.RequireRun();
        Autotest.Fields["settle_pending"] = () => R().State.Settle.Pending.Count;
        Autotest.Fields["settle_unpaid"] = () => R().State.Settle.Pending.Count(l => l.Kind == LeftKind.Unpaid);
        Autotest.Fields["settle_news"] = () => R().State.Settle.Pending.Count(l => l.Kind is LeftKind.Guard or LeftKind.Job);
        Autotest.Fields["settle_behind"] = () => SettleArea.BehindAt(R(), R().Step).Count;
        // The missions that a jump to the first unvisited neighbor leaves behind (the target of the "jump" command).
        Autotest.Fields["settle_jump_leaves"] = () =>
            R().Game.CurrentMapNode.Connections.FirstOrDefault(n => !R().State.VisitedNodes.Contains(n.UniqueID)) is { } next ? SettleArea.LeftByJump(R(), next) : -1;
        Autotest.Fields["settle_last_pay"] = () => SettleArea._lastPay;
        Autotest.Fields["settle_last_news_rep"] = () => SettleArea._lastNewsReputation;
        // settle_leave: every mission in progress is left behind now, as if its sector fell behind (mp in co-op). The co-op test galaxy is
        // not the run map, so co-op tests cannot reach a past sector by a jump.
        Autotest.Commands["settle_leave"] = _ =>
            SettleArea.Leave(R(), [.. R().Mode.Missions.Where(m => m.Completion == CompletionState.InProgress).OrderBy(m => m.MissionID)]);
        // settle_set <SettleTunables field> <value>: changes a live tunable for this run.
        Autotest.Commands["settle_set"] = arg => Autotest.SetField(R().T.Settle, arg);
        // settle_force <roll>: the next late pay roll (0 always pays, 0.99 never at the default chances).
        Autotest.Commands["settle_force"] = arg => Autotest.RequireRun().Test.SettleForcedRoll = float.Parse(arg, CultureInfo.InvariantCulture);
        // settle_client_here: every unpaid record now names the faction of the nearest station here that gives missions, and the
        // players move next to that station. Test only: the next system may have no station of the real client.
        Autotest.Commands["settle_client_here"] = _ =>
        {
            var run = R();
            var sim = run.Game.Sim;
            var ship = Autotest.ActingShip(sim) ?? throw new InvalidOperationException("no own ship");
            var station = SpaceStation.GetStations(sim, onlyOperating: true)
                .Where(s => s.GetProvidedMissions() is not null && FactionRules.GetShipFaction(s.MetaShip) is not null)
                .OrderBy(s => s.DetWorldCenter.DistanceTo(ship.DetWorldCenter)).ThenBy(s => s.StationID).Select(s => (MetaSpaceStation?)s).FirstOrDefault()
                ?? throw new InvalidOperationException("no station of a faction here");
            string faction = FactionRules.GetShipFaction(station.MetaShip)!.ID.ToString();
            foreach (var l in run.State.Settle.Pending.Where(l => l.Kind == LeftKind.Unpaid)) l.Faction = faction;
            Missions.MissionAutotest.TeleportPlayers(station.DetWorldCenter);
        };
    }
}
