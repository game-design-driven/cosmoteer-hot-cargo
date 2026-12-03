using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation;
using Halfling.Random;
using HotCargo.Content.Escorts;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Content;

/// <summary>Autotest commands and fields for the Content area (spec 77, 2668).</summary>
internal static class ContentAutotest
{
    static ContentObjective? _last;
    static Cosmoteer.Modes.Career.Missions.Mission? _lastMission;
    static double _markedDist;
    static int _markedMoney;
    static EventHandler<SimRoot>? _shadow;
    static Cosmoteer.Modes.Career.Missions.Mission? _defeatedOffer;
    static string? _use;

    internal static void Register()
    {
        ContentArea.AfterLoaded += AddLootFields;
        Autotest.Fields["content_errors"] = () => ContentRuntime.Problems.Count(p => p.StartsWith("error", StringComparison.Ordinal));
        Autotest.Fields["content_warnings"] = () => ContentRuntime.Problems.Count(p => p.StartsWith("warning", StringComparison.Ordinal));
        Autotest.Fields["content_missions"] = () => ContentRuntime.All.Count;
        Autotest.Commands["content_problems"] = _ =>
        {
            foreach (string p in ContentRuntime.Problems) Log.Info($"AUTOTEST content problem: {p}");
        };
        Autotest.Commands["content_list"] = _ =>
        {
            var t = new Tunables();
            foreach (var plan in ContentRuntime.All.OrderBy(p => p.Handle.FullId, StringComparer.Ordinal))
                Log.Info($"AUTOTEST CONTENT mission id={plan.Handle.Id} metatype={plan.Metatype} {ListOffer(plan.Definition.Offer, t)} {ListPay(plan.Definition.Pay, t)}");
        };
        Autotest.Commands["content_fixture"] = arg =>
        {
            var parts = arg.Split('|', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2) throw new InvalidOperationException("content_fixture <name> | <error text>");
            var problems = ContentRuntime.CheckFixture(parts[0], typeof(ContentAutotest).Assembly);
            foreach (string p in problems) Log.Info($"AUTOTEST content fixture {parts[0]}: {p}");
            Autotest.Check(problems.Any(p => p.StartsWith("error", StringComparison.Ordinal) && p.Contains(parts[1], StringComparison.Ordinal)), $"content fixture {parts[0]} reports an error with '{parts[1]}'");
        };
        Autotest.Fields["ms_offers"] = () => Missions.MissionArea.Offers(Sim()).Count(m => ContentRuntime.All.Any(p => p.Metatype == m.MetatypeID.ToString()));
        Autotest.Fields["ms_active"] = () => Newest() is { Completion: CompletionState.InProgress } ? 1 : 0;
        Autotest.Fields["ms_step"] = () => Objective().CurrentTrack.StepIndex;
        Autotest.Fields["ms_state"] = () => Objective().StepsState switch { CompletionState.Completed => 1, CompletionState.Failed => 2, _ => 0 };
        Autotest.Fields["ms_spawned"] = () => Objective().Spawns.Sum(s => s.Ships.Count(a => a.IsAlive));
        Autotest.Fields["ms_loaded"] = () => Objective().Spawns.Sum(s => s.Ships.Count(a => a.TargetShip is not null));
        Autotest.Fields["ms_paid"] = () => Objective().PayFired.Count;
        Autotest.Fields["ms_mission_money"] = () => Objective() is not null && _lastMission is { } m ? m.Rewards.Sum(r => r.GetRewardSortValue(Cosmoteer.Modes.Career.Missions.Rewards.Reward.SortValueType.Money, m.Game)) : 0;
        Autotest.Fields["ms_chance"] = () => Objective().FirstChancePercent(Autotest.RequireRun().Game);
        Autotest.Fields["ms_shown"] = () =>
        {
            var game = Autotest.RequireRun().Game;
            var lines = new List<Objective.DisplayLine>();
            Objective().CurrentTrack.GetDisplayLinesImpl(lines, game, CompletionState.InProgress);
            return lines.Count > 0 && Strings.KeyStringFmt("Objectives/InProgressFmt", lines[0].Text).Text.Contains('%') ? 1 : 0;
        };
        Autotest.Fields["ms_risk"] = () => Objective().Mission is { } m && ContentObjective.RiskOf(m) is { } risk ? ContentRuntimeModel.Percent(risk) : -1;
        Autotest.Commands["ms_collect"] = _ => Missions.MissionAutotest.CollectAt(Objective().Mission ?? _lastMission ?? throw new InvalidOperationException("no content mission"));
        Autotest.Commands["ms_offer"] = arg =>
        {
            Offer(arg);
            Autotest.Wait(2);
        };
        Autotest.Commands["ms_offer_defeat"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) throw new InvalidOperationException("usage: ms_offer_defeat <id> <spawn>");
            var offer = Missions.MissionArea.Offers(Sim()).FirstOrDefault(m => m.MetatypeID.ToString() == Find(parts[0]).Metatype)
                ?? throw new InvalidOperationException($"no offer of {parts[0]} in this system");
            (ContentObjective.Of(offer) ?? throw new InvalidOperationException($"the offer {parts[0]} has no content objective")).TestDefeat(Sim(), parts[1]);
            _defeatedOffer = offer;
        };
        Autotest.Fields["ms_offer_listed"] = () =>
            Missions.MissionArea.Offers(Sim()).Contains(_defeatedOffer ?? throw new InvalidOperationException("no ms_offer_defeat ran")) ? 1 : 0;
        Autotest.Commands["ms_accept"] = arg => Missions.MissionAutotest.AcceptOffer(Find(arg).Metatype);
        Autotest.Commands["ms_force"] = arg =>
        {
            if (Offer(arg) is { } plan) Missions.MissionAutotest.AcceptOffer(plan.Metatype);
        };
        Autotest.Fields["ms_focus"] = () =>
        {
            var o = Objective();
            var game = Sim().RequireGame();
            return o.CurrentRun(Sim()) is { } run && run.Focus(o.Context(o.CurrentTrack, game)) is { } f ? (int)Missions.MissionFocus.Step(game, f) : 0;
        };
        Autotest.Commands["ms_age"] = arg => Objective().Age(double.Parse(arg, CultureInfo.InvariantCulture) * 60.0);
        Autotest.Commands["ms_when"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool hit = parts[0] switch { "hit" => true, "miss" => false, _ => throw new InvalidOperationException("ms_when hit|miss [outcome]") };
            Autotest.RequireRun().Test.ContentForced = (hit, parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0);
        };
        Autotest.Commands["ms_clock"] = arg =>
        {
            var o = Objective();
            var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
            run.AddClock(o.Context(o.CurrentTrack, Sim().RequireGame()), double.Parse(arg, CultureInfo.InvariantCulture));
        };
        Autotest.Fields["ms_raiders"] = () =>
        {
            var o = Objective();
            var sim = Sim();
            var humans = sim.RequireGame().HumanPlayersIndexes;
            return o.RaidAllegiance == 0 ? 0 : Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i])
                .Count(s => !s.IsJunk && s.Metadata.PlayerIndex == o.RaidAllegiance && humans.All(h => sim.Mode.AreEnemies(s.Metadata.PlayerIndex, h)));
        };
        Autotest.Fields["ms_earned"] = () => Objective().CurrentTrack.EarnedFraction(Autotest.RequireRun().Game);
        Autotest.Commands["ms_leave"] = _ =>
        {
            var game = Autotest.RequireRun().Game;
            var line = Missions.Mechanics.LeaveEarly.Line(Objective().CurrentTrack, game) ?? throw new InvalidOperationException("the content mission shows no leave line now");
            line.OnFocused!(game);
        };
        Autotest.Commands["ms_leave_now"] = _ =>
        {
            var m = Objective().Mission ?? throw new InvalidOperationException("no content mission");
            Autotest.RequireRun().Game.NetManager.EnqueueInput(new Missions.Mechanics.LeaveEarlyInput(m.MissionID));
            Autotest.Wait(1);
        };
        Autotest.Commands["ms_step"] = _ => Objective().TestStep(Sim());
        Autotest.Commands["ms_defeat"] = arg => Objective().TestDefeat(Sim(), arg);
        Autotest.Commands["ms_always"] = arg => ContentRuntime.AlwaysOffer = arg.Trim() switch
        {
            "on" => true,
            "off" => false,
            _ => throw new InvalidOperationException("ms_always on|off"),
        };
        Autotest.Commands["ms_use"] = arg =>
        {
            _use = arg.Trim() == "any" ? null : Find(arg).Handle.FullId;
            _last = null;
            Objective();
        };
        Autotest.Commands["ms_goto"] = arg =>
        {
            var o = Objective();
            var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
            var at = run.Where(o.Context(o.CurrentTrack, Sim().RequireGame())) ?? throw new InvalidOperationException($"{o.Content}: the running step has no place");
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            at = parts switch
            {
                [] => at,
                ["inward", var d] => at - at.Normalize() * float.Parse(d, CultureInfo.InvariantCulture),
                [var d] => at + new Halfling.Geometry.Vector2(float.Parse(d, CultureInfo.InvariantCulture), 0f),
                _ => throw new InvalidOperationException("usage: ms_goto [distance | inward distance]"),
            };
            Missions.MissionAutotest.TeleportPlayers(at);
        };
        Autotest.Commands["ms_shadow"] = arg =>
        {
            float distance = float.Parse(arg, CultureInfo.InvariantCulture);
            var game = Autotest.RequireRun().Game;
            if (_shadow is not null) game.EventHub.Tick -= _shadow;
            _shadow = null;
            if (distance == 0f) return;
            _shadow = Errors.Guarded<SimRoot>("ms_shadow", (_, sim) =>
            {
                var o = Objective();
                if (o.Completion != CompletionState.InProgress || o.CurrentRun(sim) is not { } run) return;
                var c = o.Context(o.CurrentTrack, game);
                if (run.StepShip(c)?.DetLocation() is not { } lead) return;
                if (c.Def.ShipSpawn is { } spawn && o.Spawn(spawn) is { } state)
                    foreach (var a in state.Ships) if (a.TargetShip is { } ship) ship.SelfInvulnerable = true;
                var (from, to) = run.Route(c) ?? throw new InvalidOperationException($"{o.Content}: the running step has no route to shadow");
                var side = (to - from).Normalize();
                side = new Halfling.Geometry.Vector2(-side.Y, side.X);
                int i = 0;
                foreach (var s in sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).ToList())
                {
                    var spot = lead + side * (distance + 250f * i++);
                    if (s.DetWorldCenter.DistanceTo(spot) > 150f) spot = Autotest.ClearSpotNear(sim, spot, 0f, s.WorldBoundingRadius);
                    Autotest.Teleport(s, spot);
                }
            });
            game.EventHub.Tick += _shadow; // guard: _shadow is Errors.Guarded above
        };
        Autotest.Commands["ms_mark"] = _ => _markedDist = Measure("dist");
        Autotest.Fields["ms_progress"] = () => _markedDist - Measure("dist");
        Autotest.FieldPrefixes["ms_m_"] = name =>
        {
            var o = Objective();
            var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
            return run.MeasureOf(o.Context(o.CurrentTrack, Sim().RequireGame()), name)
                ?? throw new InvalidOperationException($"{o.Content}: the running step {run.GetType().Name} has no measure '{name}'");
        };
        Autotest.FieldPrefixes["ms_ships_"] = spawn => Objective().TestSpawn(spawn).Ships.Count;
        Autotest.FieldPrefixes["ms_offers_"] = id => Missions.MissionArea.Offers(Sim()).Count(m => m.MetatypeID.ToString() == Find(id).Metatype);
        Autotest.FieldPrefixes["ms_active_"] = id => Autotest.RequireRun().Mode.Missions.Count(m => m.MetatypeID.ToString() == Find(id).Metatype && m.Completion == CompletionState.InProgress);
        Autotest.Commands["ms_ready"] = _ =>
        {
            var o = Objective();
            if (o.CurrentRun(Sim()) is not MeetRun meet) throw new InvalidOperationException($"{o.Content}: no ship waits for the players");
            meet.PickReady(o.Context(o.CurrentTrack, Sim().RequireGame()));
            Autotest.Wait(2);
        };
        Autotest.Commands["ms_order"] = arg =>
        {
            var o = Objective();
            ContentOrderInput.Send(Autotest.RequireRun().Game, o.Mission ?? throw new InvalidOperationException("no content mission"), o.CurrentTrack,
                int.Parse(arg, CultureInfo.InvariantCulture));
            Autotest.Wait(1);
        };
        Autotest.Fields["ms_orders"] = () =>
        {
            var o = Objective();
            if (o.CurrentRun(Sim()) is not { } run) return 0;
            var c = o.Context(o.CurrentTrack, Sim().RequireGame());
            return c.Def.Orders.Count(row => run.Enabled(c, row.Order));
        };
        Autotest.Commands["ms_money_mark"] = _ => _markedMoney = RewardMoney();
        Autotest.Fields["ms_money_share"] = () => _markedMoney > 0 ? RewardMoney() / (double)_markedMoney : throw new InvalidOperationException("no money marked; run ms_money_mark first");
        Autotest.Commands["ms_within"] = _ => Deliver(out var c).PlaceWithin(c, 500f);
        Autotest.Commands["ms_lead"] = arg => Deliver(out var c).LeadPlayers(c, float.Parse(arg, CultureInfo.InvariantCulture));
        Autotest.Commands["ms_advance"] = arg =>
        {
            Deliver(out var c).Advance(c, float.Parse(arg, CultureInfo.InvariantCulture));
            _markedDist = Measure("dist");
        };
        Autotest.Commands["ms_expire"] = _ =>
        {
            var limits = new List<TimeLimitObjective>();
            foreach (var o in (Objective().Mission ?? throw new InvalidOperationException("the content mission is not in the log")).Objectives) o.GetObjectives(limits);
            var limit = limits.FirstOrDefault(l => l.Completion == CompletionState.InProgress) ?? throw new InvalidOperationException("the content mission has no running time limit");
            limit.StartTime = Sim().LogicalTime - limit.Duration - 1.0;
            Autotest.Wait(2);
        };
        Autotest.Commands["ms_call"] = _ =>
        {
            var game = Autotest.RequireRun().Game;
            var ship = StepShip(live: true);
            var own = OwnShipNear(ship);
            game.Gui.FloatingWindows.AddChild(new Cosmoteer.Modes.Career.Comms.CommWindow(game, own, ship));
            Autotest.Wait(1);
        };
        Autotest.Commands["ms_bring"] = _ =>
        {
            var ship = StepShip(live: true);
            var own = OwnShipNear(ship);
            Autotest.Teleport(own, Autotest.ClearSpotNear(Sim(), ship.DetWorldCenter, ship.DetWorldBoundingCircle.Radius + own.DetWorldBoundingCircle.Radius + 150f, own.DetWorldBoundingCircle.Radius));
        };
        Autotest.Commands["ms_ship_wreck"] = _ =>
        {
            var ship = StepShip(live: true);
            using var stream = new MemoryStream();
            ship.SaveDesign(stream);
            var wreck = Cosmoteer.Ships.Ship.Load(stream.ToArray(), "Test wreck", -3, spawnWithCrew: false, randSeed: 4242UL);
            wreck.WorldCenter = Autotest.ClearSpotNear(Sim(), ship.DetWorldCenter, ship.DetWorldBoundingCircle.Radius + wreck.WorldBoundingRadius + 200f, wreck.WorldBoundingRadius);
            Sim().Ships.Add(wreck);
            Log.Info($"AUTOTEST ms_ship_wreck id={wreck.UniqueID} junk={wreck.IsJunk} at {wreck.WorldCenter}");
        };
        Autotest.Commands["ms_diag"] = arg =>
        {
            var o = Objective();
            var target = o.CurrentRun(Sim())?.StepShip(o.Context(o.CurrentTrack, Sim().RequireGame()));
            var ship = target is null ? null : Sim().Ships[target.ShipID];
            string players = string.Join(" ", Sim().Ships.HumanPlayerSignificantShips.Select(h => $"{h.DetWorldCenter}"));
            Log.Info($"AUTOTEST MS {arg} step={o.CurrentTrack.StepIndex} ship={ship?.Metadata.PlainShipName} at={target?.DetLocation()} cmd={(ship?.Commands.CurConfirmedCommand as Cosmoteer.Ships.Commands.MoveCommand)?.Location} speed={ship?.Physics.Body?.LinearVelocity.Length():0} players={players}");
        };
        Autotest.Fields["ms_heat_pay"] = () => HeatPay().Sum(r => r.Heat);
        Autotest.Commands["ms_heat_pay_give"] = _ => { foreach (var r in HeatPay()) r.GiveReward(Autotest.RequireRun().Game); };
        Autotest.Commands["ms_route_dots"] = _ =>
        {
            var (from, to) = RouteNow();
            var rules = (Cosmoteer.Simulation.Doodads.POIDoodadRules)GameApp.Rules.GetDoodadRules(Missions.MissionMarkers.TargetArea);
            for (float d = 400f; d < from.DistanceTo(to); d += 400f)
                rules.SpawnAt(Sim(), from + (to - from).Normalize() * d, Halfling.Geometry.Direction.Zero, Sim().Rand, null, null, null, loadInstantly: true, scaleFactor: 60f);
        };
        Autotest.Commands["ms_route_encounters"] = _ =>
        {
            var (from, to) = RouteNow();
            var rules = (Cosmoteer.Simulation.Doodads.POIDoodadRules)GameApp.Rules.GetDoodadRules(new ID<Cosmoteer.Simulation.Doodads.DoodadRules>("yarden_zamir.poi_escort_alone"));
            var near = LeadRoute.Near(Sim(), from, to);
            foreach (var e in near)
                rules.SpawnAt(Sim(), new Halfling.Geometry.Vector2(e.At.X, e.At.Y), Halfling.Geometry.Direction.Zero, Sim().Rand, null, null, null, loadInstantly: true, scaleFactor: 180f);
            Log.Info($"AUTOTEST route encounters marked: {near.Count}");
        };
        Autotest.Commands["ms_route_camera"] = _ =>
        {
            var (from, to) = RouteNow();
            var mid = (from + to) * 0.5f;
            Autotest.Commands["camera"](string.Create(CultureInfo.InvariantCulture, $"{mid.X} {mid.Y} {from.DistanceTo(to) * 1.35f}"));
        };
        Autotest.Fields["ms_area_off"] = () =>
        {
            var o = Objective();
            var plan = o.Plan ?? throw new InvalidOperationException($"{o.Content}: no plan");
            return o.VanillaDefeats(plan).Where(x => x.Node.Defeat.Area is not null)
                .Select(x => (x.Objective.POIDoodadID is { } id && Sim().Doodads[id] is { } poi ? poi.Location : throw new InvalidOperationException($"{o.Content}: a defeat without a live area"))
                    .DistanceTo(o.SpawnOf(x.Node.Defeat.Area!).Location))
                .DefaultIfEmpty(-1).Max();
        };
        Autotest.Fields["ms_galaxy"] = () => Objective() is var o && o.GetFirstMapNode(Sim().RequireGame()) is { } node && o.IsMapNodeAssociated(node) ? 1 : 0;
        Autotest.Fields["ms_area"] = () => Objective().GetAreaLocation(Sim().RequireGame()) is null ? 0 : 1;
        Autotest.Fields["ms_here"] = () => Autotest.RequireRun().Game.CurrentMapNode.UniqueID == Objective().NodeId ? 1 : 0;
        Autotest.Commands["ms_claim"] = _ =>
        {
            var ship = StepShip(live: true);
            Sim().Mode.SetReducedShipAllegiance(ship, -3, -1);
            SimQueries.CullHomeless(ship);
            ship.Metadata.PlayerIndex = Autotest.RequireRun().Game.HumanPlayersIndexes[0];
            Autotest.Wait(2);
        };
        Autotest.Commands["ms_surrender"] = _ =>
        {
            ((Cosmoteer.Modes.Career.CareerSimModeManager)Sim().Mode).SurrenderedAIs.Add(StepShip(live: true).UniqueID);
            Autotest.Wait(1);
        };
        Autotest.Commands["ms_part_break"] = _ => { var part = StepPart(); part.OnHit(part.Health); };
        Autotest.Commands["ms_part_cut"] = _ =>
        {
            var part = StepPart();
            var cells = part.PhysicalRect.ToHashSet();
            bool Next(Halfling.Geometry.IntVector2 c) => cells.Contains(c + new Halfling.Geometry.IntVector2(1, 0)) || cells.Contains(c - new Halfling.Geometry.IntVector2(1, 0))
                || cells.Contains(c + new Halfling.Geometry.IntVector2(0, 1)) || cells.Contains(c - new Halfling.Geometry.IntVector2(0, 1));
            var around = part.Ship.Parts.Where(p => p != part && p.PhysicalRect.Any(Next)).ToList();
            foreach (var p in around) p.Health = 0;
            Log.Info($"AUTOTEST content part cut off: {around.Count} parts around it broke");
        };
        Autotest.Commands["ms_part_salvage"] = _ =>
        {
            var part = StepPart();
            for (int i = 0; i < 20 && part.Health > 0; i++) part.OnHit(part.Health, DamageType.Salvage);
        };
        Autotest.Commands["ms_camera"] = arg =>
        {
            var o = Objective();
            var at = o.CurrentRun(Sim())?.Where(o.Context(o.CurrentTrack, Sim().RequireGame())) ?? throw new InvalidOperationException($"{o.Content}: the running step has no place");
            Autotest.Commands["camera"](string.Create(CultureInfo.InvariantCulture, $"{at.X} {at.Y} {arg.Trim()}"));
        };
        Autotest.Fields["ms_markers"] = () => Objective().Spawns.Sum(s => s.Markers.Count(id => Sim().Doodads[id] is not null));
        Autotest.Commands["ms_line"] = _ =>
        {
            var game = Autotest.RequireRun().Game;
            var lines = new List<Objective.DisplayLine>();
            Objective().CurrentTrack.GetDisplayLinesImpl(lines, game, CompletionState.InProgress);
            Log.Info($"AUTOTEST content line: '{(lines.Count > 0 ? lines[0].Text.Text : "")}'");
        };
    }

    static SimRoot Sim() => Autotest.RequireRun().Game.Sim;

    static string ListOffer(Offer offer, Tunables t) => offer switch
    {
        BoardOffer b => string.Create(CultureInfo.InvariantCulture,
            $"offer=board roll={b.Roll} list={b.List} chance={b.Chance(t):0.###} needs={b.Sector?.Value ?? "-"} notIn={(b.NotIn.Count == 0 ? "-" : string.Join(",", b.NotIn.Select(f => f.Value)))}"),
        FromOutcomeOffer { Slot: null } o => $"offer=outcome list={o.List}",
        FromOutcomeOffer o => $"offer=slot list={o.List}",
        StageOffer => "offer=stage",
        _ => throw new InvalidOperationException($"content_list: no text for the offer {offer.GetType().Name}"),
    };

    static string ListPay(IReadOnlyList<PayDef> pay, Tunables t) => string.Create(CultureInfo.InvariantCulture,
        $"money={pay.OfType<MoneyPay>().Sum(p => p.Factor(t)):0.###} fame={pay.OfType<FamePay>().Sum(p => p.Factor(t)):0.###} " +
        $"rep={pay.OfType<ReputationPay>().Sum(p => p.Factor):0.###} cover={pay.OfType<EscortCoverPay>().Count()}");

    static (Halfling.Geometry.Vector2 From, Halfling.Geometry.Vector2 To) RouteNow()
    {
        var o = Objective();
        return o.CurrentRun(Sim())?.Route(o.Context(o.CurrentTrack, Sim().RequireGame())) ?? throw new InvalidOperationException($"{o.Content}: the running step has no route");
    }

    static Cosmoteer.Ships.Ship StepShip(bool live)
    {
        var o = Objective();
        var target = o.CurrentRun(Sim())?.StepShip(o.Context(o.CurrentTrack, Sim().RequireGame())) ?? throw new InvalidOperationException($"{o.Content}: the running step has no ship");
        return Sim().Ships[target.ShipID] ?? throw new InvalidOperationException($"{o.Content}: the step's ship is not live; bring a player near it first");
    }

    static Cosmoteer.Ships.Parts.Part StepPart()
    {
        var o = Objective();
        return o.CurrentRun(Sim())?.StepPart(o.Context(o.CurrentTrack, Sim().RequireGame()))
            ?? throw new InvalidOperationException($"{o.Content}: the running step has no part on a live hull; bring a player near it first");
    }

    static Cosmoteer.Ships.Ship OwnShipNear(Cosmoteer.Ships.Ship ship)
    {
        int player = Autotest.ActingPlayerIndex;
        return Sim().Ships.HumanPlayerSignificantShips.Where(s => s.Commands.CanExecuteCrewCommandsFrom(player))
            .OrderBy(s => s.DetWorldCenter.DistanceSquaredTo(ship.DetWorldCenter)).ThenBy(s => s.UniqueID).FirstOrDefault()
            ?? throw new InvalidOperationException("no own ship that takes crew orders");
    }

    static IEnumerable<Missions.HeatReward> HeatPay() =>
        (Objective().Mission ?? throw new InvalidOperationException("the content mission is not in the log")).Rewards.OfType<Missions.HeatReward>();

    static DeliverRun Deliver(out StepContext context) => RunOf<DeliverRun>(out context);

    internal static T RunOf<T>(out StepContext context) where T : StepRun
    {
        var o = Objective();
        context = o.Context(o.CurrentTrack, Sim().RequireGame());
        return o.CurrentRun(Sim()) as T ?? throw new InvalidOperationException($"{o.Content}: the running step is no {typeof(T).Name}");
    }

    internal static (ObjectiveTargetShip Ship, Halfling.Geometry.Circle Field, ID<Cosmoteer.Resources.ResourceRules> Ore) Miner()
    {
        var o = Objective();
        var plan = o.Plan ?? throw new InvalidOperationException($"{o.Content}: the content is gone or changed");
        var spawn = plan.OfferSpawns.SingleOrDefault(s => s.Required is MinerSpawn) ?? throw new InvalidOperationException($"{o.Content}: the mission has no miner");
        var (field, ore) = ContentMining.FieldOf(o.SpawnOf(((MinerSpawn)spawn.Required).Field));
        return (o.SpawnOf(spawn).Ships.Single(), field, ore);
    }

    internal static int RaiderAllegiance() => Objective().RaidAllegiance;

    static int RewardMoney() => (Objective().Mission ?? throw new InvalidOperationException("no content mission"))
        .Rewards.OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>().Sum(r => r.Money);

    static double Measure(string name)
    {
        var o = Objective();
        var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
        return run.MeasureOf(o.Context(o.CurrentTrack, Sim().RequireGame()), name) ?? throw new InvalidOperationException($"{o.Content}: the running step has no measure '{name}'");
    }

    static ContentObjective? Newest(bool running = false)
    {
        var found = new List<ContentObjective>();
        foreach (var m in Autotest.RequireRun().Mode.Missions)
            foreach (var o in m.Objectives) o.GetObjectives(found);
        return found.LastOrDefault(o => (_use is null || o.Content == _use) && (!running || o.StepsState == CompletionState.InProgress));
    }

    static ContentObjective Objective()
    {
        _last = Newest(running: true) is { } running ? running
            : _last ?? Newest() ?? throw new InvalidOperationException(_use is null ? "no accepted content mission" : $"no accepted content mission {_use}");
        _lastMission = _last.Mission ?? _lastMission;
        return _last;
    }

    static void AddLootFields()
    {
        foreach (var kind in Events.Hulks.Kinds)
        {
            string id = kind.ID;
            var cargo = kind.Loot.Where(l => !string.IsNullOrEmpty(l.ValueCargo)).Select(l => new ID<Cosmoteer.Resources.ResourceRules>(l.ValueCargo)).Distinct().ToList();
            List<Cosmoteer.Ships.Ship> Hulls() =>
                [.. Autotest.RequireRun().State.Events.Hulks.Where(h => h.Value.Kind == id).Select(h => Sim().Ships[h.Key]).OfType<Cosmoteer.Ships.Ship>()];
            Autotest.Fields[$"ms_loot_{id}"] = () => Hulls().Count;
            Autotest.Fields[$"ms_loot_cargo_{id}"] = () => Hulls().Sum(s => cargo.Sum(r => Events.FleetHold.Stored(s, r)));
        }
    }

    static ContentRuntime.MissionPlan? Offer(string arg)
    {
        var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var plan = Find(parts[0]);
        bool outcome = plan.Definition.Offer is FromOutcomeOffer;
        var root = outcome ? SimQueries.AnchorShip(Sim())?.DetWorldCenter ?? throw new InvalidOperationException("no working human ship") : default;
        ContentRuntime.SpawnOffer(Sim(), plan, new FastRand(Sim().Rand.UInt64()), root, anyNebula: parts is [_, "nonebula"]);
        return outcome ? null : plan;
    }

    static ContentRuntime.MissionPlan Find(string id) =>
        ContentRuntime.TryPlan(id) ?? ContentRuntime.All.SingleOrDefault(p => p.Handle.Id == id) ?? throw new InvalidOperationException($"no content mission '{id}'");
}
