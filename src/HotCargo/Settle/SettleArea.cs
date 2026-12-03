using System.Globalization;
using Cosmoteer.Data;
using Cosmoteer.Factions;
using Cosmoteer.Game;
using Cosmoteer.GalaxyMap;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Cosmoteer.Ships.Special;
using Cosmoteer.Simulation;
using Halfling.Random;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Events;
using HotCargo.Onboarding;
using HotCargo.Telemetry;
using HotCargo.Ux;

namespace HotCargo.Settle;

/// <summary>
/// Spec 2700 to 2719: missions that the players leave behind on the run map. At each arrival, the missions whose systems are all
/// behind the furthest step end as abandoned. A guard job or another client job brings news later; a finished job whose pay waited
/// gets one late pay roll at the next station of its client. Sim logic only: the arrival hook and the sim tick, on every machine.
/// </summary>
public static class SettleArea
{
    /// <summary>Tests: the last late pay (money for all players, 0 for a refusal) and the last news reputation change.</summary>
    static int _lastPay = -1, _lastNewsReputation; // static-state: autotest diagnostic last settle results

    internal static string Text(string key) => Strings.GetText("HotCargoSettle/" + key);

    internal static string Format(string key, params object?[] args) => Strings.FormatText("HotCargoSettle/" + key, args);

    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) => t.Settle.Validate(require));
        Run.Hooks.SystemEntered += OnSystemEntered;
        Run.Hooks.Tick += OnTick;
        AddAutotest();
    }

    /// <summary>Spec 2700: Hot Cargo mode on the run map.</summary>
    static bool Active(Run run) =>
        run.PressureActive && run.T.Settle.Enabled && Run.Hooks.SectorOf(run, run.Game.CurrentMapNode) is not null;

    /// <summary>Spec 2700: the leaf objectives that are still active. Sequential and AnyOrder (also TimeLimit) only hold others.</summary>
    static List<Objective> ActiveSteps(Mission m)
    {
        var list = new List<Objective>();
        foreach (var root in m.Objectives) root.GetObjectives(list, o => o is not (SequentialObjective or AnyOrderObjective), activeOnly: true);
        return list;
    }

    /// <summary>
    /// Spec 2700: the systems that a mission still needs: the systems of its active steps that have one; with none, the system of its
    /// offer. Limit: a step without a system (a hand-over with a contact somewhere) counts only through the offer system. Revisit if a
    /// mission sends the players into a later sector without a step that names it.
    /// </summary>
    static List<MapNode> Systems(Run run, Mission m)
    {
        var nodes = ActiveSteps(m).Select(o => o.GetFirstMapNode(run.Game)).OfType<MapNode>().Distinct().ToList();
        if (nodes.Count == 0 && m.SpawnedAt is { } at && run.Game.Map.Nodes[at.MapNodeID] is { } offered) nodes.Add(offered);
        return nodes;
    }

    /// <summary>Spec 2700, 2706: missions in progress that are behind at this step, in mission ID order.</summary>
    internal static List<Mission> BehindAt(Run run, int step) =>
        run.Mode.Missions.Where(m => m.Completion == CompletionState.InProgress)
            .Where(m => SettleModel.Behind(Systems(run, m).Select(n => Run.Hooks.SectorOf(run, n)).ToList(), step))
            .OrderBy(m => m.MissionID).ToList();

    /// <summary>Spec 2706: the missions that a jump to this system leaves behind. Empty off the run map.</summary>
    public static int LeftByJump(Run run, MapNode? destination) =>
        Active(run) && destination is not null && Run.Hooks.SectorOf(run, destination) is { } to ? BehindAt(run, Math.Max(run.Step, to)).Count : 0;

    /// <summary>Spec 2702: a guard step: the players keep a ship or a place alive (vanilla ProtectShips, the escorts, and every objective that says so).</summary>
    static bool Guards(Objective o) => o is ProtectShipsObjective or Missions.IMeetingEscort { Escort: not null } or Missions.IGuardJob { Guards: true };

    static LeftKind KindOf(Mission m)
    {
        var steps = ActiveSteps(m);
        var kind = SettleModel.Kind(m.Faction is not null, steps.Count > 0 && steps.All(o => o is ReceiveRewardsObjective), steps.Any(Guards));
        // Spec 2702: a chain stage keeps its own result rows for "abandoned" (spec 25), so it brings no news of its own.
        return kind is LeftKind.Guard or LeftKind.Job && MissionSelect.KindOf(m) == MissionKind.Chain ? LeftKind.None : kind;
    }

    static void OnSystemEntered(Run run, bool firstVisit)
    {
        if (Active(run)) Leave(run, BehindAt(run, run.Step));
    }

    /// <summary>Spec 2701 to 2704: the missions end as left behind, each with its record, lines and telemetry. Sim logic.</summary>
    static void Leave(Run run, List<Mission> left)
    {
        if (left.Count == 0) return;
        var game = run.Game;
        var lines = new List<string>();
        foreach (var m in left)
        {
            var kind = KindOf(m);
            string title = MissionTitle.Plain(m);
            string faction = m.Faction is { } f ? f.ToString() : "";
            string system = Systems(run, m).FirstOrDefault()?.Name ?? "";
            int reward = m.Rewards.Sum(r => r.GetRewardSortValue(Reward.SortValueType.Money, game));
            var record = new LeftMission
            {
                Title = title, Faction = faction, Kind = kind, System = system, Reward = reward,
                NewsAt = run.State.GameSeconds + run.T.Settle.NewsDelaySeconds,
                Seed = (uint)m.MissionID.GetHashCode(), // determinism: ObjectID.GetHashCode is the object ID
            };
            string line = Format("LeftFmt", Esc(title));
            if (kind is LeftKind.Unpaid && reward > 0)
            {
                var (chance, share) = Deal(run, record.FactionId);
                line += " " + Format("UnpaidFmt", Esc(title), FactionName(record.FactionId), EventText.Money(reward), SettleModel.Percent(chance), SettleModel.Percent(share));
                run.State.Settle.Pending.Add(record);
            }
            else if (kind is LeftKind.Guard or LeftKind.Job) run.State.Settle.Pending.Add(record);
            lines.Add(line);
            RunLog.Add(run, RunLogKind.Job, line);
            Log.Info($"settle: left {m.MetatypeID} {m.MissionID} '{title}' kind={kind} faction={faction} reward={reward}");
            Tele.Emit(Cat.Missions, "settle.left", (m, record), static (w, x) =>
            {
                w.WriteString("metatype", x.m.MetatypeID.ToString());
                w.WriteString("mission", x.record.Title);
                w.WriteString("kind", x.record.Kind.ToString());
                w.WriteString("faction", x.record.Faction);
                w.WriteNumber("reward", x.record.Reward);
            });
            run.Mode.Missions.RemoveMission(m);
        }
        Run.OnNextFrame(() => UxKit.Guard("settle left lines", () =>
        {
            foreach (var l in lines) UxKit.ChatLine(game, l);
            ShipAlerts.Banner(game, Text("LeftBanner"), Cosmoteer.Gui.WidgetRules.Instance.BadTextColor);
        }));
    }

    /// <summary>Spec 2705: the late pay chance and share with this faction now.</summary>
    static (float Chance, float Share) Deal(Run run, ID<FactionRules> faction)
    {
        var t = run.T.Settle;
        float rep = Diplomacy.DiplomacyModel.ReputationShare(run.Mode.GetFactionReputation(faction), run.T.Diplomacy.ReputationScale);
        float score = SettleModel.Score(rep, run.State.Heat, t.LatePayHeatWeight);
        return (SettleModel.Lerp(t.LatePayChanceMin, t.LatePayChanceMax, score), SettleModel.Lerp(t.LatePayShareMin, t.LatePayShareMax, score));
    }

    static void OnTick(Run run, SimRoot sim, double dt)
    {
        var pending = run.State.Settle.Pending;
        if (pending.Count == 0) return;
        double now = run.State.GameSeconds;
        // The station check runs once per game second, from the game time alone, so every co-op machine runs it at the same tick.
        bool scan = Math.Floor(now) != Math.Floor(now - dt);
        foreach (var l in pending.ToList())
        {
            if (l.Kind is LeftKind.Guard or LeftKind.Job)
            {
                if (now < l.NewsAt) continue;
                pending.Remove(l);
                News(run, l);
            }
            else if (scan && StationOf(run, sim, l.FactionId) is { } station)
            {
                pending.Remove(l);
                LatePay(run, l, station);
            }
        }
    }

    /// <summary>Spec 2704: a live station of the faction that talks (not refusing, spec 657), near a human ship. Lowest ID first.</summary>
    static Cosmoteer.Ships.Ship? StationOf(Run run, SimRoot sim, ID<FactionRules> faction)
    {
        float range = run.T.Settle.LatePayRange;
        var ships = sim.Ships.HumanPlayerSignificantShips.ToList();
        if (ships.Count == 0) return null;
        return SpaceStation.GetStations(sim, onlyOperating: true)
            .Select(s => s.PhysicalShip).OfType<Cosmoteer.Ships.Ship>()
            .Where(s => FactionRules.GetShipFaction(s)?.ID == faction && !Factions.FactionsArea.Refuses(run, null, s))
            .Where(s => ships.Any(h => h.DetWorldCenter.DistanceTo(s.DetWorldCenter) <= range))
            .OrderBy(s => s.UniqueID).FirstOrDefault();
    }

    /// <summary>Spec 2705: one roll; a hit pays the share at once, split between the human players like vanilla mission money.</summary>
    static void LatePay(Run run, LeftMission l, Cosmoteer.Ships.Ship station)
    {
        var (chance, share) = Deal(run, l.FactionId);
        float roll = run.Test.SettleForcedRoll ?? new FastRand(l.Seed, 0x4C41_5445_5041_59UL).Single();
        run.Test.SettleForcedRoll = null;
        bool hit = roll < chance;
        int pay = hit ? SettleModel.Pay(l.Reward, share, run.T.Settle.LatePayRoundTo) : 0;
        if (pay > 0)
        {
            var players = new List<Cosmoteer.Game.PlayerState>();
            run.Game.GetHumanPlayerStates(players, deterministic: true);
            int each = pay / Math.Max(1, run.Game.LogicalHumanPlayerCount);
            foreach (var p in players) p.AddMoney(each);
        }
        _lastPay = pay;
        string name = Esc(station.Metadata.PlainShipName);
        string line = Format(hit ? "LatePaidFmt" : "LateRefusedFmt", name, Esc(l.Title), EventText.Money(pay), SettleModel.Percent(share), SettleModel.Percent(chance));
        RunLog.Add(run, RunLogKind.Job, line);
        Say(run.Game, line, hit);
        Log.Info($"settle: late pay '{l.Title}' at {station.Metadata.PlainShipName}: chance={chance:0.000} roll={roll:0.000} share={share:0.000} pay={pay}");
        Tele.Emit(Cat.Missions, "settle.late_pay", (l, chance, roll, share, pay), static (w, x) =>
        {
            w.WriteString("mission", x.l.Title);
            w.WriteString("faction", x.l.Faction);
            w.WriteNumber("reward", x.l.Reward);
            w.WriteNumber("chance", x.chance);
            w.WriteNumber("roll", x.roll);
            w.WriteNumber("share", x.share);
            w.WriteNumber("paid", x.pay);
        });
    }

    /// <summary>
    /// Spec 2703: the news of a job left behind. A guard job: the client blames the players, and its enemy (the corporate ally and the
    /// corporate rival, spec 640) likes them more. Another job: a small loss with the client.
    /// </summary>
    static void News(Run run, LeftMission l)
    {
        var t = run.T.Settle;
        bool guard = l.Kind == LeftKind.Guard;
        var parts = new List<string> { Format(guard ? "GuardNewsFmt" : "JobNewsFmt", Esc(l.System), Esc(l.Title), FactionName(l.FactionId)) };
        int lost = ChangeReputation(run, l.FactionId, -(guard ? t.GuardReputation : t.JobReputation), parts);
        int gained = 0;
        if (guard && Enemy(run, l.FactionId) is { } enemy) gained = ChangeReputation(run, enemy, t.GuardEnemyReputation, parts);
        _lastNewsReputation = lost;
        string line = string.Join(" ", parts);
        RunLog.Add(run, RunLogKind.Job, line);
        Say(run.Game, line, good: false);
        Log.Info($"settle: news '{l.Title}' kind={l.Kind} faction={l.Faction} reputation={lost} enemy={gained}");
        Tele.Emit(Cat.Missions, "settle.news", (l, lost, gained), static (w, x) =>
        {
            w.WriteString("mission", x.l.Title);
            w.WriteString("kind", x.l.Kind.ToString());
            w.WriteString("faction", x.l.Faction);
            w.WriteNumber("reputation", x.lost);
            w.WriteNumber("enemy_reputation", x.gained);
        });
    }

    /// <summary>Spec 640, 2703: the corporate ally and the corporate rival are each other's enemy. Other factions have none.</summary>
    static ID<FactionRules>? Enemy(Run run, ID<FactionRules> faction)
    {
        var (ally, rival) = Factions.FactionsArea.Roles(run);
        return faction.Equals(ally.ID) ? rival.ID : faction.Equals(rival.ID) ? ally.ID : null;
    }

    /// <summary>Reputation in standard mission reputation at the sector tier (the unit of event and chain reputation, spec 81).</summary>
    static int ChangeReputation(Run run, ID<FactionRules> faction, float units, List<string> parts)
    {
        int amount = (int)MathF.Round(units * GameData.StandardMissionReputation(run.CurrentTier));
        if (amount == 0) return 0;
        run.Mode.AddFactionReputation(faction, amount);
        parts.Add(EventText.Reputation(faction, amount));
        return amount;
    }

    static string FactionName(ID<FactionRules> faction) => Cosmoteer.GameApp.Rules.GetFactionRules(faction).NameKey.Text;

    static string Esc(string text) => Halfling.StringTools.EscapeForXml(text);

    static void Say(GameRoot game, string line, bool good) =>
        Run.OnNextFrame(() => UxKit.Guard("settle line", () =>
        {
            UxKit.ChatLine(game, line);
            var w = Cosmoteer.Gui.WidgetRules.Instance;
            ShipAlerts.Banner(game, MissionTitle.Plain(line), good ? w.GoodTextColor : w.BadTextColor);
        }));

    static void AddAutotest()
    {
        static Run R() => Autotest.RequireRun();
        Autotest.Fields["settle_pending"] = () => R().State.Settle.Pending.Count;
        Autotest.Fields["settle_unpaid"] = () => R().State.Settle.Pending.Count(l => l.Kind == LeftKind.Unpaid);
        Autotest.Fields["settle_news"] = () => R().State.Settle.Pending.Count(l => l.Kind is LeftKind.Guard or LeftKind.Job);
        Autotest.Fields["settle_behind"] = () => BehindAt(R(), R().Step).Count;
        // The missions that a jump to the first unvisited neighbor leaves behind (the target of the "jump" command).
        Autotest.Fields["settle_jump_leaves"] = () =>
            R().Game.CurrentMapNode.Connections.FirstOrDefault(n => !R().State.VisitedNodes.Contains(n.UniqueID)) is { } next ? LeftByJump(R(), next) : -1;
        Autotest.Fields["settle_last_pay"] = () => _lastPay;
        Autotest.Fields["settle_last_news_rep"] = () => _lastNewsReputation;
        // settle_leave: every mission in progress is left behind now, as if its sector fell behind (mp in co-op). The co-op test galaxy is
        // not the run map, so co-op tests cannot reach a past sector by a jump.
        Autotest.Commands["settle_leave"] = _ =>
            Leave(R(), [.. R().Mode.Missions.Where(m => m.Completion == CompletionState.InProgress).OrderBy(m => m.MissionID)]);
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
            Missions.MissionArea.TeleportPlayers(station.DetWorldCenter);
        };
    }
}
