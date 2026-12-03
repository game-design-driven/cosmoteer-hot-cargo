using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Friendly;

/// <summary>Autotest commands and fields for the Friendly area (spec 1360+).</summary>
internal static class FriendlyAutotest
{
    static int _money, _theft, _crew;

    internal static void Register()
    {
        Autotest.Fields["fr_trouble"] = () => Autotest.RequireRun().State.Friendly.Troublemakers.Count;
        Autotest.Fields["fr_trouble_thief"] = () => Autotest.RequireRun().State.Friendly.Troublemakers.FirstOrDefault()?.Thief == true ? 1 : 0;
        Autotest.Fields["fr_trouble_pay"] = () => Autotest.RequireRun().State.Friendly.Troublemakers.FirstOrDefault()?.Pay ?? 0;
        Autotest.Commands["fr_free_bunk"] = _ =>
        {
            var ship = Sim().Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).First();
            ship.Crew.Assigned.OrderBy(c => c.UniqueID).First().Delete(killed: false);
        };
        Autotest.Commands["fr_trouble_kill"] = _ =>
        {
            var tm = Autotest.RequireRun().State.Friendly.Troublemakers.FirstOrDefault() ?? throw new InvalidOperationException("no troublemaker aboard");
            (Sim().Crew[tm.Soul] ?? throw new InvalidOperationException("the troublemaker is gone")).Delete(killed: true);
        };
        Autotest.Commands["fr_money_mark"] = _ =>
        {
            var run = Autotest.RequireRun();
            _money = run.Game.GetPlayerState(run.Game.LocalPlayerIndex, deterministic: true).Money;
            _theft = -(int)MathF.Round((run.State.Friendly.Troublemakers.FirstOrDefault()?.Pay ?? 0) * run.T.Friendly.TroublemakerTheftFactor);
            _crew = Sim().Ships.HumanPlayerSignificantShips.Sum(s => s.Crew.Assigned.Count);
        };
        Autotest.Fields["fr_trouble_theft"] = () => _theft;
        Autotest.Fields["fr_crew_delta"] = () => Sim().Ships.HumanPlayerSignificantShips.Sum(s => s.Crew.Assigned.Count) - _crew;
        Autotest.Fields["fr_money_delta"] = () => Autotest.RequireRun().Game.GetPlayerState(Autotest.RequireRun().Game.LocalPlayerIndex, deterministic: true).Money - _money;
        Autotest.Commands["fr_set"] = arg => Autotest.SetField(Autotest.RequireRun().T.Friendly, arg);
        AddApprenticeAutotest();
        Autotest.Fields["fr_player_ships"] = () => Sim().Ships.HumanPlayerShips.Count(s => s.Metadata.PlayerIndex == Autotest.RequireRun().Game.LocalPlayerIndex);
        Autotest.Fields["fr_joined"] = () => Join.Last is { } id && Sim().Ships[id] is { } s && s.Commands.IsCommandableByLocalPlayer && s.AI is null ? 1 : 0;
        Autotest.Fields["fr_joined_crew"] = () => Join.Last is { } id && Sim().Ships[id] is { } s
            ? s.Crew.Assigned.All(c => c.PlayerIndex == s.Metadata.PlayerIndex) ? s.Crew.Assigned.Count : -1 : -1;
    }

    static void AddApprenticeAutotest()
    {
        Autotest.Fields["fr_leaving"] = () => Autotest.RequireRun().State.Diplomacy.Leaving.Count;
        Autotest.Fields["fr_debtors"] = () => Autotest.RequireRun().State.Friendly.Debtors.Count;
        Autotest.Fields["fr_debtor_hired"] = () => Autotest.RequireRun().State.Friendly.Debtors.FirstOrDefault() is { } d
            && Autotest.RequireRun().State.Diplomacy.Hires.Any(h => h.Ship == d.Ship) ? 1 : 0;
        Autotest.Commands["fr_debtor_end"] = _ =>
        {
            var d = Autotest.RequireRun().State.Friendly.Debtors.FirstOrDefault() ?? throw new InvalidOperationException("no debtor");
            d.Until = Autotest.RequireRun().State.GameSeconds;
            Autotest.Wait(1);
        };
        Autotest.Fields["fr_wayfarers"] = () => Autotest.RequireRun().State.Friendly.Wayfarers.Count;
        Autotest.Fields["fr_wayfarer_sides"] = () =>
        {
            var sim = Sim();
            var me = SimQueries.FirstHumanShip(sim) ?? throw new InvalidOperationException("no player ship");
            var w = Autotest.RequireRun().State.Friendly.Wayfarers.Select(id => sim.Ships[id]).FirstOrDefault(s => s is not null) ?? throw new InvalidOperationException("no Wayfarer");
            var enemy = sim.Ships.Where(s => !s.IsJunk && s.IsSignificant && s.IsEnemiesWith(me)).MinBy(s => s.DetWorldCenter.DistanceSquaredTo(me.DetWorldCenter));
            return !w.IsEnemiesWith(me) && (enemy is null || w.IsEnemiesWith(enemy)) ? 1 : 0;
        };
        Autotest.Fields["fr_wayfarer_health"] = () => FirstWayfarer() is { } w ? w.Parts.Sum(x => x.Health) / (double)w.Parts.Sum(x => x.Rules.MaxHealth) : -1;
        Autotest.Commands["fr_damage_wayfarer"] = _ =>
        {
            var w = FirstWayfarer() ?? throw new InvalidOperationException("no Wayfarer");
            foreach (var part in w.Parts.ToList()) part.Health = Math.Max(1, part.Health / 2);
        };
        Autotest.Commands["fr_help_reset"] = _ => Autotest.RequireRun().State.Friendly.HelpRolled.Clear();
        Autotest.Fields["fr_help_rolled"] = () => Autotest.RequireRun().State.Friendly.HelpRolled.Count;
        Autotest.Commands["fr_idle_enemies"] = _ =>
        {
            var sim = Sim();
            var players = sim.Ships.HumanPlayerSignificantShips.ToList();
            foreach (var e in sim.Ships.Where(s => !s.IsJunk && players.Any(p => s.IsEnemiesWith(p))).ToList()) e.AI = null;
        };
        Autotest.Commands["fr_attack"] = _ =>
        {
            var sim = Sim();
            foreach (var p in sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).ToList())
                if (sim.Ships.Where(s => !s.IsJunk && s.IsSignificant && s.IsEnemiesWith(p)).MinBy(s => s.DetWorldCenter.DistanceSquaredTo(p.DetWorldCenter)) is { } e)
                    Hunters.HunterOrders.Attack(p, e);
        };
        Autotest.Commands["fr_wayfarers_far"] = _ =>
        {
            var me = SimQueries.FirstHumanShip(Sim()) ?? throw new InvalidOperationException("no player ship");
            PayItForward.Arrive(Autotest.RequireRun(), Sim(), me.DetWorldCenter + new Halfling.Geometry.Vector2(20000f, 0f));
        };
        Autotest.Fields["fr_wayfarer_stasis"] = () => PayItForward.StasisWayfarers(Sim()).Count;
        Autotest.Fields["fr_forward_done"] = () => Autotest.RequireRun().State.Friendly.PayForwardDone ? 1 : 0;
        Autotest.Commands["fr_kill_enemies"] = arg =>
        {
            var sim = Sim();
            var players = sim.Ships.HumanPlayerSignificantShips.ToList();
            float range = arg.Trim() == "all" ? float.MaxValue : 4000f;
            foreach (var e in sim.Ships.Where(s => !s.IsJunk && s.IsSignificant && players.Any(p => s.IsEnemiesWith(p) && s.DetWorldCenter.DistanceTo(p.DetWorldCenter) <= range)).ToList())
                foreach (var part in e.Parts.ToList()) part.Health = 0;
            Autotest.Wait(1);
        };
        Autotest.Fields["fr_apprentices"] = () => Autotest.RequireRun().State.Friendly.Apprentices.Count;
        Autotest.Fields["fr_apprentice_fights"] = () => Autotest.RequireRun().State.Friendly.Apprentices.FirstOrDefault()?.Fights ?? -1;
        Autotest.Fields["fr_apprentice_hired"] = () => Autotest.RequireRun().State.Friendly.Apprentices.FirstOrDefault() is { } a
            && Autotest.RequireRun().State.Diplomacy.Hires.Any(h => h.Ship == a.Ship) ? 1 : 0;
        Autotest.Commands["fr_apprentice_end"] = _ =>
        {
            var a = Autotest.RequireRun().State.Friendly.Apprentices.FirstOrDefault() ?? throw new InvalidOperationException("no apprentice");
            a.Until = Autotest.RequireRun().State.GameSeconds;
            Autotest.Wait(1);
        };
        Autotest.Commands["fr_kill_enemy"] = _ =>
        {
            var sim = Sim();
            var me = SimQueries.FirstHumanShip(sim) ?? throw new InvalidOperationException("no player ship");
            var enemy = sim.Ships.Where(s => !s.IsJunk && s.IsSignificant && s.IsEnemiesWith(me)).MinBy(s => s.DetWorldCenter.DistanceSquaredTo(me.DetWorldCenter))
                ?? throw new InvalidOperationException("no enemy ship");
            Log.Info($"AUTOTEST killing {enemy.Metadata.PlainShipName}");
            foreach (var part in enemy.Parts.ToList()) part.Health = 0;
            Autotest.Wait(1);
        };
    }

    static Ship? FirstWayfarer() => Autotest.RequireRun().State.Friendly.Wayfarers.Select(id => Sim().Ships[id]).FirstOrDefault(s => s is not null);

    static SimRoot Sim() => Autotest.RequireRun().Game.Sim ?? throw new InvalidOperationException("no sim");
}
