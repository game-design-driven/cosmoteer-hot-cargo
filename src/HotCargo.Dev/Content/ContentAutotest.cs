using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Generators.Simulation;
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
    static readonly Dictionary<string, double> _marked = [];
    static int _markedMoney;
    static EventHandler<SimRoot>? _shadow;
    static Cosmoteer.Modes.Career.Missions.Mission? _defeatedOffer;
    static string? _use;
    /// <summary>Spec 2665: the progress of the mission before the last smoke action, and the actions in a row that made none.</summary>
    static (CompletionState State, Objective? Leaf, int Step, int Confirms)? _smokeBefore;
    static int _smokeStalls;
    /// <summary>A step that needs more than one action (a field that runs dry, then raiders) moves on by the second; three is stuck.</summary>
    const int MaxSmokeStalls = 3;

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
        // content_list: each content mission with its offer and pay (tools/balance/missions.py), and the content that
        // tools/content-coverage.py counts (spec 2665): each step, roll outcome, page and page outcome.
        Autotest.Commands["content_list"] = _ =>
        {
            var t = new Tunables();
            foreach (var plan in ContentRuntime.All.OrderBy(p => p.Handle.FullId, StringComparer.Ordinal))
            {
                Log.Info($"AUTOTEST CONTENT mission id={plan.Handle.Id} full={plan.Handle.FullId} metatype={plan.Metatype} {ListOffer(plan.Definition.Offer, t)} {ListPay(plan.Definition.Pay, t)}");
                foreach (var (step, track) in plan.Tree.Flatten())
                    Log.Info($"AUTOTEST CONTENT step id={step.Name} mission={plan.Handle.FullId} kind={(track < 0 ? "vanilla" : "content")}");
                foreach (var roll in plan.Rolls)
                    Log.Info($"AUTOTEST CONTENT roll id={roll.Name} mission={plan.Handle.FullId} hit={roll.Required.Hit.Count} miss={roll.Required.Miss.Count}");
            }
            foreach (var page in Pages())
            {
                Log.Info($"AUTOTEST CONTENT page id={page.ID}");
                for (int c = 0; c < page.Choices.Length; c++)
                    Log.Info($"AUTOTEST CONTENT outcome page={page.ID} choice={c + 1} outcomes={page.Choices[c].Outcomes.Length}");
            }
        };
        // Spec 2665: content_smoke adds two lines for each content mission and each page to the script: a step, and ms_smoke or
        // page_smoke. The list comes from the loaded content, so new content needs no test change (the game test content-smoke).
        Autotest.Commands["content_smoke"] = _ => Autotest.Inject([
            .. ContentRuntime.All.OrderBy(p => p.Handle.FullId, StringComparer.Ordinal).SelectMany(p => new[] { $"step smoke.mission.{p.Handle.Id}", $"ms_smoke {p.Handle.FullId}" }),
            .. Pages().SelectMany(e => new[] { $"step smoke.page.{e.ID}", $"page_smoke {e.ID}" }),
        ]);
        // ms_smoke <id> (spec 2665): puts the mission into the log the way a player gets it (SmokeStart), then ms_smoke_step runs it to its
        // end. A mission that cannot start here is not covered: it logs why, and tools/content-coverage.py lists it if no other test runs it.
        Autotest.Commands["ms_smoke"] = arg =>
        {
            var plan = Find(arg.Trim());
            _use = plan.Handle.FullId;
            _last = null;
            _smokeStalls = 0;
            if (SmokeStart(plan) is { } why)
            {
                Log.Info($"AUTOTEST CONTENT SMOKE not covered: {plan.Handle.FullId}: {why}");
                _use = null;
                return;
            }
            // A mission that spawns into the log (a Return or Arrival stage) arrives some ticks later.
            Autotest.WaitFor(() => Objective().TestLeaf() is not null || Objective().Completion != CompletionState.InProgress, 10, $"{plan.Handle.FullId} in the log");
            Autotest.Inject(["ms_smoke_step 0"]);
        };
        // ms_smoke_step <n>: one action on the leaf of the step tree that runs now, the way a player would (ms_step, ms_defeat,
        // ms_collect), then the next ms_smoke_step. A failed mission, or no end after a limit of actions, fails with the mission's ID.
        Autotest.Commands["ms_smoke_step"] = arg =>
        {
            int done = int.Parse(arg, CultureInfo.InvariantCulture);
            var o = Objective();
            var plan = o.Plan ?? throw new InvalidOperationException($"{o.Content}: the content is gone or changed");
            if (o.Completion == CompletionState.Failed) throw new InvalidOperationException($"{o.Content}: the mission failed in the smoke test (the log line 'content mission {o.Content}: fails' says why)");
            if (o.Completion == CompletionState.Completed)
            {
                Log.Info($"AUTOTEST CONTENT SMOKE mission {o.Content} ends after {done} actions");
                _use = null;
                return;
            }
            var leaf = o.TestLeaf();
            // Each step takes one action; a step can take more ticks than one wait (a spawn that loads, a payment input).
            int limit = 3 * plan.Tree.Flatten().Count() + 5;
            if (done >= limit || _smokeStalls >= MaxSmokeStalls)
                throw new InvalidOperationException($"{o.Content}: {(done >= limit ? $"no end after {done} smoke actions" : $"no progress after {_smokeStalls} smoke actions in a row")}; it waits at {(leaf is { } l ? LeafName(o, l.Node, l.Objective) : "no step a player acts on")}; lines: {Lines(o)}");
            // The players kill the mission's raiders as they come (a Clear spawn, waves): a step can wait for them.
            var sim = Sim();
            foreach (var raider in LiveRaiders()) sim.Ships.Remove(raider, dispose: true, handleLostShip: false);
            var track = leaf?.Objective as ContentSteps;
            // A step whose ship is in stasis: the players go to it first, and it loads at once, as it would when they arrive.
            if (track is not null && o.TestShipAway(sim, track) is { } far)
            {
                Log.Info($"AUTOTEST CONTENT SMOKE {o.Content}: the players go to the ship of {LeafName(o, leaf!.Value.Node, track)}");
                SmokeTeleport(far);
            }
            var before = SmokeProgress(o);
            switch (leaf?.Node)
            {
                // A step that waits for a Confirm order gets the click (spec 2637).
                case TrackNode when o.TestConfirms(sim, track!) is [var order, ..]:
                    ContentOrderInput.Send(Autotest.RequireRun().Game, o.Mission ?? throw new InvalidOperationException($"{o.Content}: the mission is not in the log"), track!, order);
                    break;
                case TrackNode: o.TestStep(sim, track!); break;
                case VanillaDefeatNode d: o.TestDefeat(sim, d.Defeat.Target.Name); break;
                case CollectPayNode: Missions.MissionAutotest.CollectAt(o.Mission ?? throw new InvalidOperationException($"{o.Content}: the mission is not in the log")); break;
                case VanillaBringNode b:
                    Log.Info($"AUTOTEST CONTENT SMOKE not covered: {o.Content}: the step {b.Step.Name} is a vanilla resource delivery, which needs real play");
                    _use = null;
                    return;
                case null: break;
                default: throw new InvalidOperationException($"{o.Content}: the smoke test has no action for the step node {leaf.Value.Node.GetType().Name}");
            }
            // The progress wait is its own script line: an action can wait for something first (ms_collect waits for the station), and one
            // wait must not replace the other.
            _smokeBefore = before;
            Autotest.Inject(["ms_smoke_wait", $"ms_smoke_step {done + 1}"]);
        };
        // ms_smoke_wait: the fewest ticks after a smoke action. The next action comes when the mission moves on (another step, a new
        // order, its end), else after 3 s, so a step that needs more time (a wave that spawns) gets one more action. Three actions in a
        // row without progress fail the mission at once (ms_smoke_step).
        Autotest.Commands["ms_smoke_wait"] = _ =>
        {
            var o = Objective();
            var before = _smokeBefore ?? throw new InvalidOperationException("ms_smoke_wait runs only after ms_smoke_step");
            Autotest.WaitFor(() => SmokeProgress(o) != before, 3, $"{o.Content} to move on", then: () => _smokeStalls = 0, onTimeout: () => _smokeStalls++);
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
        Autotest.Fields["ms_raiders"] = () => LiveRaiders().Count;
        // ms_raiders_kill: removes the raiders that ms_raiders counts, as the players kill them.
        Autotest.Commands["ms_raiders_kill"] = _ =>
        {
            foreach (var ship in LiveRaiders()) Sim().Ships.Remove(ship, dispose: true, handleLostShip: false);
            Autotest.Wait(2);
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
        // Spec 141: ms_leave_dialogs counts the leave dialogs that opened, ms_leave_open is 1 while one is open, and ms_leave_lines counts the
        // missions in progress that show a leave line now.
        Autotest.Fields["ms_leave_dialogs"] = () => Missions.Mechanics.LeaveEarly.DialogsShown;
        Autotest.Fields["ms_leave_open"] = () => Missions.Mechanics.LeaveEarly.OpenDialogText is null ? 0 : 1;
        Autotest.Fields["ms_leave_lines"] = () => Autotest.RequireRun().Mode.Missions.Count(m => m.Completion == CompletionState.InProgress && LeaveLines(m) > 0);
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
        // ms_mark [measure]: remembers a measure of the running step (default dist). ms_gain_<measure>: how much it grew since.
        Autotest.Commands["ms_mark"] = arg => Mark(arg.Trim() is "" ? "dist" : arg.Trim());
        Autotest.Fields["ms_progress"] = () => _marked.GetValueOrDefault("dist") - Measure("dist");
        Autotest.FieldPrefixes["ms_gain_"] = name => Measure(name) - (_marked.TryGetValue(name, out double at) ? at : throw new InvalidOperationException($"no mark of '{name}'; run ms_mark {name} first"));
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
            Mark("dist");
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

        // ms_spawn_goto <spawn>: the players to the place of a spawn of the mission (its first ship, else its latest object).
        Autotest.Commands["ms_spawn_goto"] = arg => Missions.MissionAutotest.TeleportPlayers(SpawnPlace(arg.Trim()));
        // ms_ship_goto <spawn> [distance]: the running step's live ship to the place of a spawn (this far east of it), and the players 600
        // north of the ship.
        Autotest.Commands["ms_ship_goto"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length is < 1 or > 2) throw new InvalidOperationException("usage: ms_ship_goto <spawn> [distance]");
            var ship = StepShip(live: true);
            var spot = SpawnPlace(parts[0]) + new Halfling.Geometry.Vector2(parts.Length == 2 ? float.Parse(parts[1], CultureInfo.InvariantCulture) : 0f, 0f);
            Autotest.Teleport(ship, Autotest.ClearSpotNear(Sim(), spot, 0f, ship.WorldBoundingRadius));
            Missions.MissionAutotest.TeleportPlayers(ship.DetWorldCenter + new Halfling.Geometry.Vector2(0f, 600f));
        };
        Autotest.Commands["ms_ship_kill"] = _ =>
        {
            Sim().Ships.Remove(StepShip(live: true), dispose: true, handleLostShip: false);
            Autotest.Wait(2);
        };
        // ms_ship_fire <parts>: stray hits set this many parts of the running step's live ship on fire at full strength (vanilla
        // cosmoteer.fire), spread from nose to tail. The measures fire and foam count the burning cells and the cells with foam.
        Autotest.Commands["ms_ship_fire"] = arg =>
        {
            var ship = StepShip(live: true);
            int n = int.Parse(arg, CultureInfo.InvariantCulture);
            var fire = GameApp.Rules.Statuses[new ID<Cosmoteer.Ships.Statuses.StatusType>("cosmoteer.fire")];
            var parts = ship.Parts.OrderBy(p => p.Location.Y).ThenBy(p => p.Location.X).ToList();
            for (int i = 0; i < n; i++)
                foreach (var cell in parts[i * parts.Count / n].PhysicalRect)
                    ship.Statuses.ApplyStatus(fire, cell, -1f, 75f, null, null, null);
            Log.Info($"AUTOTEST fire on {n} parts of {ship.Metadata.PlainShipName}: {ship.Statuses.GetStatusCount(fire)} burning cells, crew {ship.Crew.Assigned.Count}");
        };
        // ms_drop <field> <n>: n units of the ore of a field spawn loose next to the running step's live ship, as a player drops them.
        Autotest.Commands["ms_drop"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) throw new InvalidOperationException("usage: ms_drop <field> <n>");
            var (_, ore) = ContentMining.FieldOf(Objective().TestSpawn(parts[0]));
            var ship = StepShip(live: true);
            SimQueries.DropLoose(Sim(), ship.DetWorldCenter, ship.WorldBoundingRadius + 100f, ore, int.Parse(parts[1], CultureInfo.InvariantCulture));
        };

        // Spec 1860: ms_field_skip_gap_<POI type>: the POIs of that type with the tag of the mission's field minus the POIs that the last
        // field pick skipped. 0 when the pick skips each of them and nothing else.
        Autotest.FieldPrefixes["ms_field_skip_gap_"] = type =>
        {
            var sim = Sim();
            var objects = Missions.MissionArea.ExistingSpawnTags(sim);
            int ofType = objects.TryGetValue(new ID<SimObjectSpawner>(Field().Def.FieldTag.Value), out var pois)
                ? pois.Count(p => p.UniqueID is { } id && sim.Doodads[id]?.Rules.ID.ToString() == type) : 0;
            return ofType - ContentMining.LastSkippedPois;
        };
        // ms_field_block <sun|pirate|wanderer>: the field pick (spec 1860) on the mission's field. Unblocked it picks the field (the
        // control). sun: a test sun whose heat zone reaches 500 into the field; not picked. pirate: a hostile ship with a spawn tag of the
        // field's own group, at 80 % of its radius; not picked. wanderer: a hostile ship without such a tag at the same place; still picked.
        Autotest.Commands["ms_field_block"] = arg =>
        {
            var (def, state) = Field();
            var (field, _) = ContentMining.FieldOf(state);
            var sim = Sim();
            var own = Missions.Mechanics.MiningFields.OwnShipTags(sim, new ID<Cosmoteer.Simulation.Doodads.DoodadRules>(def.FieldPoi.Value));
            Log.Info($"AUTOTEST field own ship tags: [{string.Join(" ", own.Order())}]");
            Autotest.Check(Missions.Mechanics.MiningFields.Pick(sim, [field], own) is not null, $"unblocked, the field at {field.Center} is picked");
            var run = Autotest.RequireRun();
            Cosmoteer.Ships.Ship? hostile = null;
            switch (arg.Trim())
            {
                case "sun":
                    run.Test.HeatZoneTestSuns.Add((field.Center + new Halfling.Geometry.Vector2(field.Radius + 1000f, 0f), 500f, 1500f));
                    break;
                case "pirate" or "wanderer":
                    int enemy = ((Cosmoteer.Modes.Career.CareerSimModeManager)sim.Mode).AllocUniquePlayerIndex();
                    float at = field.Radius * 0.8f;
                    var tag = arg.Trim() == "pirate" ? own.Order().First() : new ID<SimObjectSpawner>("hc_test_wanderer");
                    Missions.Mechanics.WaveSpawns.Spawn(sim, field.Center, 0f, 1, 1, HostileTags, enemy, tag, at, at);
                    hostile = sim.Ships.Single(s => s.Metadata.PlayerIndex == enemy);
                    break;
                default:
                    throw new InvalidOperationException($"ms_field_block needs sun, pirate or wanderer, not '{arg}'");
            }
            try
            {
                bool picked = Missions.Mechanics.MiningFields.Pick(sim, [field], own) is not null;
                bool want = arg.Trim() == "wanderer";
                Autotest.Check(picked == want, $"with a {arg.Trim()}, the field at {field.Center} is {(want ? "" : "not ")}picked");
            }
            finally
            {
                run.Test.HeatZoneTestSuns.Clear();
                if (hostile is not null) sim.Ships.Remove(hostile, dispose: true, handleLostShip: false);
            }
        };

        // Objects of this system with a spawn tag (content spawns add theirs with Tags): ships, doodads and objects in stasis.
        // ms_objects_<tag> counts them; ms_sun_min_<tag> and ms_sun_max_<tag> are their smallest and largest distance to the nearest sun;
        // ms_units_<resource>@<tag> is the resource in the parts of the live ships with the tag.
        Autotest.FieldPrefixes["ms_objects_"] = tag => Tagged(Missions.MissionArea.ExistingSpawnTags(Sim()), tag).Count;
        Autotest.FieldPrefixes["ms_sun_min_"] = tag => Tagged(Missions.MissionArea.ExistingSpawnTags(Sim()), tag).Min(SunDistance);
        Autotest.FieldPrefixes["ms_sun_max_"] = tag => Tagged(Missions.MissionArea.ExistingSpawnTags(Sim()), tag).Max(SunDistance);
        Autotest.FieldPrefixes["ms_units_"] = arg =>
        {
            var parts = arg.Split('@');
            if (parts.Length != 2) throw new InvalidOperationException("usage: ms_units_<resource>@<tag>");
            var resource = new ID<Cosmoteer.Resources.ResourceRules>(parts[0]);
            var tag = new ID<SimObjectSpawner>(parts[1]);
            var sim = Sim();
            return Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i]).Where(s => s.HasTag(tag))
                .Sum(s => s.Parts.Sum(p => p.Rules.Resources.Where(r => r.Type == resource).Sum(r => r.Quantity)));
        };
        // Spec 105, 2626: ms_beyond_gates counts the objects of the content board offers that lie farther from the system center than the
        // farthest FTL gate. ms_census logs the offers, and each such object's distance from the center and the nearest gate.
        Autotest.Fields["ms_beyond_gates"] = () => Census(log: false);
        Autotest.Commands["ms_census"] = _ => Census(log: true);
    }

    /// <summary>The vanilla ship tag of the hostile ship of ms_field_block. Any combat ship: the field pick reads only its spawn tag and allegiance.</summary>
    static readonly string[] HostileTags = ["combat"];

    static readonly ID<SimObjectSpawner> SunTag = new("sun");

    /// <summary>The live raiders of the mission: ships of its raider allegiance that are hostile to every player.</summary>
    static List<Cosmoteer.Ships.Ship> LiveRaiders()
    {
        var o = Objective();
        var sim = Sim();
        var humans = sim.RequireGame().HumanPlayersIndexes;
        return o.RaidAllegiance == 0 ? [] : [.. Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i])
            .Where(s => !s.IsJunk && s.Metadata.PlayerIndex == o.RaidAllegiance && humans.All(h => sim.Mode.AreEnemies(s.Metadata.PlayerIndex, h)))];
    }

    /// <summary>The place of a spawn of the mission: its first ship (also in stasis), else its latest object.</summary>
    static Halfling.Geometry.Vector2 SpawnPlace(string spawn)
    {
        var state = Objective().TestSpawn(spawn);
        return state.Ships.FirstOrDefault()?.DetLocation() ?? state.Location;
    }

    /// <summary>The field spawn of the mission (spec 1860) and its state. A mission with no field or with two fails loudly.</summary>
    static (FieldSpawn Def, ContentObjective.SpawnState State) Field()
    {
        var o = Objective();
        var plan = o.Plan ?? throw new InvalidOperationException($"{o.Content}: the content is gone or changed");
        var spawn = plan.OfferSpawns.SingleOrDefault(s => s.Required is FieldSpawn) ?? throw new InvalidOperationException($"{o.Content}: the mission has no field");
        return ((FieldSpawn)spawn.Required, o.SpawnOf(spawn));
    }

    static void Mark(string measure) => _marked[measure] = Measure(measure);

    /// <summary>The leave lines (spec 141) that the mission's objectives show now.</summary>
    static int LeaveLines(Cosmoteer.Modes.Career.Missions.Mission m)
    {
        var game = Autotest.RequireRun().Game;
        var found = new List<Objective>();
        m.GetObjectives(found);
        return found.OfType<Missions.Mechanics.ILeaveEarly>().Count(o => Missions.Mechanics.LeaveEarly.Line(o, game) is not null);
    }

    static List<Halfling.Geometry.Vector2> Tagged(SpawnedObjectCollection objects, string tag) =>
        objects.TryGetValue(new ID<SimObjectSpawner>(tag), out var list) ? [.. list.Select(so => so.Location.Center)] : [];

    static float SunDistance(Halfling.Geometry.Vector2 at) =>
        Sim().Doodads.Where(d => d.Tags?.Contains(SunTag) == true).Select(d => d.Location.DistanceTo(at)).DefaultIfEmpty(float.NaN).Min();

    /// <summary>
    /// Counts the objects of the content board offers (spec 2626: objects with the spawn tag of a board mission's spawn) that lie farther
    /// from the system center than the farthest FTL gate. With log, it also writes one line: the offers, and each object's distance from
    /// the center and the nearest gate.
    /// </summary>
    static int Census(bool log)
    {
        var sim = Sim();
        var objects = Missions.MissionArea.ExistingSpawnTags(sim);
        var gates = Tagged(objects, "ftl_gate");
        if (gates.Count == 0) throw new InvalidOperationException("no FTL gate in this system");
        float gateRing = gates.Max(g => g.Length);
        var board = ContentRuntime.All.Where(p => p.Definition.Offer is BoardOffer).ToList();
        var tags = board.SelectMany(p => p.OfferSpawns).Select(ContentRuntime.SpawnTag).Distinct().Order(StringComparer.Ordinal);
        int beyond = 0;
        var parts = new List<string>();
        foreach (string tag in tags)
        {
            var at = Tagged(objects, tag);
            beyond += at.Count(p => p.Length > gateRing);
            if (at.Count > 0) parts.Add($"{tag}=[{string.Join(" ", at.Select(p => $"{p.Length:0}/{gates.Min(g => g.DistanceTo(p)):0}"))}]");
        }
        if (log)
        {
            var metatypes = board.Select(p => p.Metatype).ToHashSet();
            Log.Info($"AUTOTEST CENSUS {Autotest.RequireRun().Mode.CurrentSectorType.ID}: offers={Missions.MissionArea.Offers(sim).Count(m => metatypes.Contains(m.MetatypeID.ToString()))} "
                + $"objects (center/gate): {string.Join(" ", parts)}");
            Log.Info($"AUTOTEST CENSUS gates at {string.Join(" ", gates.Select(g => $"{g.Length:0}"))}; asteroid fields={Tagged(objects, "asteroid_field_poi").Count}; military stations={Tagged(objects, "military_station").Count}; mission objects past the farthest gate={beyond}");
        }
        return beyond;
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
        Place(plan, anyNebula: parts is [_, "nonebula"]);
        return plan.Definition.Offer is FromOutcomeOffer ? null : plan;
    }

    /// <summary>Spawns the offer of the mission here; an outcome mission places from the fleet and goes into the log at once.</summary>
    /// <returns>The objective of the new offer; null when the offer placed nothing.</returns>
    static ContentObjective? Place(ContentRuntime.MissionPlan plan, bool anyNebula)
    {
        var root = plan.Definition.Offer is FromOutcomeOffer ? SimQueries.AnchorShip(Sim())?.DetWorldCenter ?? throw new InvalidOperationException("no working human ship") : default;
        return ContentRuntime.SpawnOffer(Sim(), plan, new FastRand(Sim().Rand.UInt64()), root, anyNebula);
    }

    /// <summary>
    /// Spec 2665: puts the mission into the log the way a player gets it. A board or slot offer spawns here and is accepted, with the items
    /// that the accept input loads (MissionCargo, spec 1101). An outcome mission goes into the log at once. A chain stage mission runs
    /// through its chain: the chain starts at the nearest chain station, moves to the stage, and spawns the mission like its tick does.
    /// </summary>
    /// <returns>Why the mission cannot start here; null when it is in the log.</returns>
    static string? SmokeStart(ContentRuntime.MissionPlan plan)
    {
        var sim = Sim();
        var run = Autotest.RequireRun();
        Cosmoteer.Modes.Career.Missions.Mission accepted;
        switch (plan.Definition.Offer)
        {
            case StageOffer:
                var found = Chains.ChainLibrary.InOrder.SelectMany(ch => ch.Stages.Select(st => (Chain: ch, Stage: st))).FirstOrDefault(x => x.Stage.Mission == plan.Handle.FullId);
                if (found.Chain is not { } chain) return "no chain stage runs the mission";
                var at = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships");
                if (Chains.ChainRunner.Stations(sim).OrderBy(st => st.DetWorldCenter.DistanceSquaredTo(at)).ThenBy(st => st.StationID).Select(st => (Cosmoteer.Ships.Special.MetaSpaceStation?)st).FirstOrDefault() is not { } station)
                    return "no chain station in this system";
                run.State.Chains.AssignedNodes.Add(sim.NodeId());
                var c = Chains.ChainRunner.Start(run, sim, chain, station);
                Chains.ChainRunner.Advance(run, chain, c, found.Stage.ID);
                Chains.ChainRunner.SpawnMission(run, sim, c, found.Stage, found.Stage.Where == Chains.StageWhere.Station ? station.DetWorldCenter : at);
                if (c.MissionId is not { } id) return $"the stage {found.Stage.ID} of the chain {chain.ID} spawned no mission here";
                // A Return or Arrival stage mission spawns into the log and arrives some ticks later (ms_smoke waits for it).
                if (found.Stage.Where != Chains.StageWhere.Station) return null;
                var list = station.GetProvidedMissions() ?? throw new InvalidOperationException($"the chain station of {chain.ID} offers no missions");
                accepted = list[id] ?? throw new InvalidOperationException($"the stage mission of {chain.ID} is not offered at its station");
                list.RemoveMission(accepted);
                run.Mode.Missions.AddMission(accepted, track: true);
                break;
            case FromOutcomeOffer:
                return Place(plan, anyNebula: true) is null ? "the offer places nothing in this system" : null;
            default:
                if (Place(plan, anyNebula: true) is null) return "the offer places nothing in this system";
                accepted = Missions.MissionAutotest.AcceptOffer(plan.Metatype);
                break;
        }
        Events.MissionCargo.Load(sim, accepted, run.Game.LocalPlayerIndex);
        return null;
    }

    /// <summary>
    /// Spec 2665: the players to a place, and the objects near it out of stasis at once (vanilla loads them at its next stasis update,
    /// up to some seconds later). Single player.
    /// </summary>
    static void SmokeTeleport(Halfling.Geometry.Vector2 at)
    {
        var sim = Sim();
        SimQueries.TeleportPlayers(sim, at, clear: true);
        sim.Stasis.ForceSpawnsNear(at).Dispose();
    }

    /// <summary>What changes when a smoke action took effect: the mission's state, the step that runs, and the Confirm orders it offers.</summary>
    static (CompletionState State, Objective? Leaf, int Step, int Confirms) SmokeProgress(ContentObjective o) =>
        o.Completion != CompletionState.InProgress ? (o.Completion, null, -1, 0)
        : o.TestLeaf() is not { } leaf ? (o.Completion, null, -1, 0)
        : (o.Completion, leaf.Objective, (leaf.Objective as ContentSteps)?.StepIndex ?? -1, leaf.Objective is ContentSteps t ? o.TestConfirms(Sim(), t).Count : 0);

    /// <summary>The lines that the mission shows now, for a message.</summary>
    static string Lines(ContentObjective o)
    {
        var lines = new List<Objective.DisplayLine>();
        o.GetDisplayLinesImpl(lines, Autotest.RequireRun().Game, CompletionState.InProgress);
        return string.Join(" | ", lines.Select(l => l.Text.Text));
    }

    /// <summary>The pages that open as a page (a signal wreck has none, spec 2353), in file order.</summary>
    static IEnumerable<Events.EventRules> Pages() => Events.EventLibrary.InOrder.Where(e => e.Wreck.Length == 0);

    /// <summary>The step of a leaf of the step tree, for a message.</summary>
    static string LeafName(ContentObjective o, StepNode node, Objective objective) => node switch
    {
        TrackNode when objective is ContentSteps track => o.CurrentStep(track) is not null ? o.StepsOf(track)[track.StepIndex].Name : $"the end of track {track.Track}",
        VanillaDefeatNode d => d.Step.Name,
        VanillaBringNode b => b.Step.Name,
        CollectPayNode c => c.Step.Name,
        _ => node.GetType().Name,
    };

    static ContentRuntime.MissionPlan Find(string id) =>
        ContentRuntime.TryPlan(id) ?? ContentRuntime.All.SingleOrDefault(p => p.Handle.Id == id) ?? throw new InvalidOperationException($"no content mission '{id}'");
}
