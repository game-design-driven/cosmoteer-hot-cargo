using System.Globalization;
using Cosmoteer.Modes.Career.Comms;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Hunters;
using HotCargo.SharedChoice;
using HotCargo.Ui;

namespace HotCargo.Pursuit;

/// <summary>Autotest commands and fields for the Pursuit area (spec 900 to 949).</summary>
internal static class PursuitAutotest
{
    static int _hackerButtons;
    static long _moneyMark;

    static Run R() => Autotest.RequireRun();
    static SimRoot Sim() => R().Game.Sim;

    static Ship HackerShip() =>
        (R().State.Pursuit.Hacker is { } id ? Sim().Ships[id] : null) ?? throw new InvalidOperationException("no live hacker ship");

    static Ship Me() => Autotest.ActingShip(Sim()) ?? throw new InvalidOperationException("no player ship");

    static List<Halfling.Geometry.Vector2> BlockaderLocations()
    {
        var ids = R().State.Pursuit.Blockaders;
        var live = ids.Select(id => Sim().Ships[id]).OfType<Ship>().Select(sh => sh.DetWorldCenter);
        var frozen = Sim().Stasis.Where(s => ids.Contains(s.ReservedObjectID)).Select(s => s.Location);
        return live.Concat(frozen).ToList();
    }

    internal static void Register()
    {
        Autotest.Commands["pu_set"] = arg => Autotest.SetField(R().T.Pursuit, arg);
        Autotest.Commands["pu_pace"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 3) throw new InvalidOperationException("pu_pace needs: kind MaxPerRun MinGapSeconds");
            var e = R().T.Pursuit.Events.FirstOrDefault(x => x.Kind == p[0]) ?? throw new InvalidOperationException($"no pacer kind {p[0]}");
            e.MaxPerRun = int.Parse(p[1], CultureInfo.InvariantCulture);
            e.MinGapSeconds = float.Parse(p[2], CultureInfo.InvariantCulture);
        };
        Autotest.Commands["pu_gain"] = arg => R().AddHeat(float.Parse(arg, CultureInfo.InvariantCulture), Sim());
        Autotest.Commands["pu_scout"] = _ =>
            Autotest.Check(HunterSpawner.Hunters(Sim()).OrderBy(h => h.UniqueID).FirstOrDefault() is { } h && Scout.Start(R(), Sim(), h.UniqueID), "a hunter became a scout");
        Autotest.Commands["pu_scoutnear"] = arg =>
        {
            var s = R().State.Pursuit.Scouts.FirstOrDefault() ?? throw new InvalidOperationException("no scout");
            var ship = Sim().Ships[s.Ship] ?? throw new InvalidOperationException("scout is not live");
            float d = float.Parse(arg, CultureInfo.InvariantCulture);
            var dir = Halfling.Geometry.Vector2.FromAngle(s.RelayAt.DirectionTo(ship.DetWorldCenter));
            Autotest.Teleport(ship, s.RelayAt + dir * d);
        };
        Autotest.Commands["pu_focusscout"] = _ =>
        {
            var s = R().State.Pursuit.Scouts.FirstOrDefault() ?? throw new InvalidOperationException("no scout");
            var ship = Sim().Ships[s.Ship] ?? throw new InvalidOperationException("scout is not live");
            var me = Me();
            var dir = Halfling.Geometry.Vector2.FromAngle(ship.DetWorldCenter.DirectionTo(me.DetWorldCenter));
            Autotest.Teleport(me, ship.DetWorldCenter + dir * 1200f);
            me.FocusCamera(playSound: false);
            Sim().Camera.ViewController.ZoomToFit(new Halfling.Geometry.Vector2(3200f));
        };
        Autotest.Commands["pu_relaynear"] = arg =>
        {
            var relay = Blockade.RelayAt(R(), Sim()) ?? throw new InvalidOperationException("no blockade relay");
            var me = Me();
            var dir = Halfling.Geometry.Vector2.FromAngle(relay.DirectionTo(me.DetWorldCenter));
            Autotest.Teleport(me, relay + dir * float.Parse(arg, CultureInfo.InvariantCulture));
        };
        Autotest.Commands["pu_camerarelay"] = arg =>
        {
            var relay = Blockade.RelayAt(R(), Sim()) ?? throw new InvalidOperationException("no blockade relay");
            Autotest.Commands["camera"](string.Create(CultureInfo.InvariantCulture, $"{relay.X} {relay.Y} {arg.Trim()}"));
        };
        Autotest.Commands["pu_blockade"] = _ =>
        {
            Autotest.Check(Pacer.MayStart(R(), PacedKinds.Blockade), "pacer allows a blockade");
            Autotest.Check(Blockade.Start(R(), Sim(), HunterSpawner.Hunters(Sim()).OrderBy(h => h.UniqueID).Select(h => h.UniqueID).ToList()), "blockade started");
        };
        Autotest.Commands["pu_blockadenear"] = arg =>
        {
            var at = BlockaderLocations();
            if (at.Count == 0) throw new InvalidOperationException("no blockade ship");
            var center = at.Aggregate(Halfling.Geometry.Vector2.Zero, (sum, v) => sum + v) / at.Count;
            var me = Me();
            var dir = Halfling.Geometry.Vector2.FromAngle(center.DirectionTo(me.DetWorldCenter));
            Autotest.Teleport(me, center + dir * float.Parse(arg, CultureInfo.InvariantCulture));
        };
        Autotest.Commands["pu_outage"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Outage.Start(R(), double.Parse(p[0], CultureInfo.InvariantCulture), natural: p.Length > 1 && p[1] == "natural");
        };
        Autotest.Commands["pu_outage_due"] = arg => R().State.Pursuit.OutageDueAt = R().State.GameSeconds + double.Parse(arg, CultureInfo.InvariantCulture);
        Autotest.Commands["pu_hacker"] = _ => Autotest.Check(Hacker.Spawn(R(), Sim()), "hacker spawned");
        Autotest.Commands["pu_hacker_near"] = arg =>
            Autotest.Teleport(HackerShip(), Autotest.ClearSpotNear(Sim(), Me().DetWorldCenter, float.Parse(arg, CultureInfo.InvariantCulture), HackerShip().WorldBoundingRadius));
        Autotest.Commands["pu_hacker_open"] = _ => R().Game.Gui.FloatingWindows.AddChild(new CommWindow(R().Game, Me(), HackerShip()));
        Autotest.Commands["pu_hacker_page"] = _ =>
        {
            var page = HackerShip().AI?.GetDialogueExchange(Me()) as HailPage ?? throw new InvalidOperationException("the hacker has no hail page");
            _hackerButtons = page.Buttons.Count(b => b.SelfInputActive);
            Log.Info($"AUTOTEST HACKER PAGE: {page.PrimaryDialogue.Replace('\n', ' ')} | buttons: " +
                     string.Join(" | ", page.Buttons.Select(b => (b.SelfInputActive ? "" : "(off) ") + b.Text)));
        };
        Autotest.Commands["pu_hacker_pick"] = arg =>
        {
            int option = arg.Trim() switch { "pay" => Hacker.OptionPay, "decline" => Hacker.OptionDecline, _ => throw new InvalidOperationException("pu_hacker_pick needs: pay | decline") };
            R().Game.NetManager.EnqueueInput(new SharedChoiceInput(Hacker.DomainName, Hacker.Serial(HackerShip()), SharedChoiceAction.Choose, option));
        };
        Autotest.Commands["pu_started"] = arg => Pacer.Started(R(), arg.Trim());
        Autotest.Commands["pu_killscout"] = _ =>
        {
            var scouts = R().State.Pursuit.Scouts.ToList();
            if (scouts.Count == 0) throw new InvalidOperationException("no scout");
            foreach (var s in scouts)
            {
                if (Sim().Ships[s.Ship] is { } ship)
                    foreach (var part in ship.Parts.ToList()) part.Health = 0;
                else if (Sim().Stasis.FirstOrDefault(x => x.ReservedObjectID == s.Ship) is { } stasis)
                    Sim().Stasis.RemoveStasisSpawner(stasis);
                else throw new InvalidOperationException($"scout {s.Ship} is neither live nor in stasis");
            }
        };
        Autotest.Commands["pu_addmoney"] = arg =>
        {
            foreach (int p in R().Game.HumanPlayersIndexes) R().Game.GetPlayerState(p, deterministic: true).AddMoney(int.Parse(arg, CultureInfo.InvariantCulture));
        };
        Autotest.Commands["pu_setmoney"] = arg =>
        {
            int money = int.Parse(arg, CultureInfo.InvariantCulture);
            foreach (int p in R().Game.HumanPlayersIndexes) { var ps = R().Game.GetPlayerState(p, deterministic: true); ps.AddMoney(money - ps.Money); }
        };
        Autotest.Commands["pu_money"] = _ => _moneyMark = R().Game.GetPlayerState(R().Game.LocalPlayerIndex, deterministic: true).Money;

        Autotest.Fields["pu_scouts"] = () => R().State.Pursuit.Scouts.Count;
        Autotest.Fields["pu_scoutdist"] = () => R().State.Pursuit.Scouts.FirstOrDefault() is { } s && Sim().Ships[s.Ship] is { } sh ? sh.DetWorldCenter.DistanceTo(s.RelayAt) : -1;
        Autotest.Fields["pu_blockaders"] = () => R().State.Pursuit.Blockaders.Count;
        Autotest.Fields["pu_parkdist"] = () => Blockade.RelayAt(R(), Sim()) is { } relay
            ? BlockaderLocations().Select(v => (double)v.DistanceTo(relay)).DefaultIfEmpty(-1).Max()
            : -1;
        Autotest.Fields["pu_blockade"] = () => R().State.Pursuit.BlockadeRelay is null ? 0 : 1;
        Autotest.Fields["pu_outage"] = () => Outage.SecondsLeft(R());
        Autotest.Fields["pu_outage_due"] = () => R().State.Pursuit.OutageDueAt;
        Autotest.Fields["pu_hacker"] = () => R().State.Pursuit.Hacker is null ? 0 : 1;
        Autotest.Fields["pu_hacker_done"] = () => R().State.Pursuit.HackerDone ? 1 : 0;
        Autotest.Fields["pu_hacker_buttons"] = () => _hackerButtons;
        Autotest.Fields["pu_hacker_price"] = () => Hacker.Price(R());
        Autotest.Fields["pu_moneyspent"] = () => _moneyMark - R().Game.GetPlayerState(R().Game.LocalPlayerIndex, deterministic: true).Money;
        Autotest.Fields["pu_ramp"] = () => Director.RampFactor(R());
        Autotest.Fields["pu_fleet"] = () => Director.FleetFactor(R(), Sim());
        Autotest.Fields["pu_interval"] = () => Director.IntervalFactor(R());
        Autotest.Fields["pu_events"] = () => R().State.Pursuit.Started.Count;
        foreach (string kind in new[] { PacedKinds.Blockade, PacedKinds.Outage, PacedKinds.Hacker, PacedKinds.RelayLockdown })
        {
            Autotest.Fields["pu_may_" + kind.ToLowerInvariant()] = () => Pacer.MayStart(R(), kind) ? 1 : 0;
            Autotest.Fields["pu_count_" + kind.ToLowerInvariant()] = () => Pacer.Count(R(), kind);
        }
    }
}
