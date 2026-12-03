using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation;
using Halfling.Random;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Content.Escorts;

namespace HotCargo.Content;

/// <summary>
/// Entry point of the Content area (spec 77): mission content as C# that the game compiles from the content folder of every enabled
/// mod. Register adds the generic test commands (spec 2668); the load runs after the rules and the ship designs load.
/// </summary>
public static class ContentArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) => t.Stash.Validate(require));
        Run.Hooks.GameStarted += _ => ContentObjective.LastCreated = null;
        Autotest.Fields["content_errors"] = () => ContentRuntime.Problems.Count(p => p.StartsWith("error", StringComparison.Ordinal));
        Autotest.Fields["content_warnings"] = () => ContentRuntime.Problems.Count(p => p.StartsWith("warning", StringComparison.Ordinal));
        Autotest.Fields["content_missions"] = () => ContentRuntime.All.Count;
        // content_problems: logs every content problem of the load.
        Autotest.Commands["content_problems"] = _ =>
        {
            foreach (string p in ContentRuntime.Problems) Log.Info($"AUTOTEST content problem: {p}");
        };

        // content_list: logs one line for each content mission (spec 2697 item 11): its ID, metatype, offer, and pay factors at the default
        // tunables. tools/balance/missions.py reads the lines from the log of the game test content-check.
        Autotest.Commands["content_list"] = _ =>
        {
            var t = new Tunables();
            foreach (var plan in ContentRuntime.All.OrderBy(p => p.Handle.FullId, StringComparer.Ordinal))
                Log.Info($"AUTOTEST CONTENT mission id={plan.Handle.Id} metatype={plan.Metatype} {ListOffer(plan.Definition.Offer, t)} {ListPay(plan.Definition.Pay, t)}");
        };

        // content_fixture <name> | <error text>: checks one bad story of tests/content (spec 2667); the check must report an error with the text.
        Autotest.Commands["content_fixture"] = arg =>
        {
            var parts = arg.Split('|', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2) throw new InvalidOperationException("content_fixture <name> | <error text>");
            var problems = ContentRuntime.CheckFixture(parts[0]);
            foreach (string p in problems) Log.Info($"AUTOTEST content fixture {parts[0]}: {p}");
            Autotest.Check(problems.Any(p => p.StartsWith("error", StringComparison.Ordinal) && p.Contains(parts[1], StringComparison.Ordinal)), $"content fixture {parts[0]} reports an error with '{parts[1]}'");
        };
        Autotest.Fields["ms_offers"] = () => Missions.MissionArea.Offers(Sim()).Count(m => ContentRuntime.All.Any(p => p.Metatype == m.MetatypeID.ToString()));
        // Accepted content missions that run. 0 before the accept: a co-op script waits on it without an error.
        Autotest.Fields["ms_active"] = () => Newest() is { Completion: CompletionState.InProgress } ? 1 : 0;
        Autotest.Fields["ms_step"] = () => Objective().CurrentTrack.StepIndex;
        Autotest.Fields["ms_state"] = () => Objective().StepsState switch { CompletionState.Completed => 1, CompletionState.Failed => 2, _ => 0 };
        Autotest.Fields["ms_spawned"] = () => Objective().Spawns.Sum(s => s.Ships.Count(a => a.IsAlive));
        // Ships of the newest content mission that are loaded in the sim. A new spawn can wait in stasis for some ticks (alive, not loaded),
        // so a co-op script waits on this before a command that acts on the ships.
        Autotest.Fields["ms_loaded"] = () => Objective().Spawns.Sum(s => s.Ships.Count(a => a.TargetShip is not null));
        Autotest.Fields["ms_paid"] = () => Objective().PayFired.Count;
        // Money that the mission itself still holds (vanilla mission rewards, the contract bonus among them, spec 102).
        Autotest.Fields["ms_mission_money"] = () => Objective() is not null && _lastMission is { } m ? m.Rewards.Sum(r => r.GetRewardSortValue(Cosmoteer.Modes.Career.Missions.Rewards.Reward.SortValueType.Money, m.Game)) : 0;
        // The first live chance on the objective line, as a whole percent (spec 974).
        Autotest.Fields["ms_chance"] = () => Objective().FirstChancePercent(Autotest.RequireRun().Game);
        // 1 when the objective line, formatted the way the vanilla mission log formats it, holds a percent (a live chance token).
        Autotest.Fields["ms_shown"] = () =>
        {
            var game = Autotest.RequireRun().Game;
            var lines = new List<Objective.DisplayLine>();
            Objective().CurrentTrack.GetDisplayLinesImpl(lines, game, CompletionState.InProgress);
            return lines.Count > 0 && Strings.KeyStringFmt("Objectives/InProgressFmt", lines[0].Text).Text.Contains('%') ? 1 : 0;
        };
        // Spec 38: the risk chance of the newest content mission (its risk roll, as the mission list shows it), as a whole percent; -1: no risk roll.
        Autotest.Fields["ms_risk"] = () => Objective().Mission is { } m && ContentObjective.RiskOf(m) is { } risk ? ContentRuntimeModel.Percent(risk) : -1;
        // ms_collect: flies to the offering station and collects the pay of the newest content mission (its CollectPay step).
        Autotest.Commands["ms_collect"] = _ => Missions.MissionArea.CollectAt(Objective().Mission ?? _lastMission ?? throw new InvalidOperationException("no content mission"));
        // ms_offer <id> [nonebula]: spawns the offer of a content mission now, with the sim random source: a board offer at the system
        // center; an outcome mission (Offers.FromOutcome) at the first human ship, straight into the log. nonebula: its spawns ignore
        // their nebula rules (the start system has no storm).
        Autotest.Commands["ms_offer"] = arg =>
        {
            Offer(arg);
            Autotest.Wait(2);
        };
        // ms_offer_defeat <id> <spawn>: removes the ships of a spawn of the first offer of the content mission in this system (C2: a dead
        // courier removes its offer).
        Autotest.Commands["ms_offer_defeat"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) throw new InvalidOperationException("usage: ms_offer_defeat <id> <spawn>");
            var offer = Missions.MissionArea.Offers(Sim()).FirstOrDefault(m => m.MetatypeID.ToString() == Find(parts[0]).Metatype)
                ?? throw new InvalidOperationException($"no offer of {parts[0]} in this system");
            (ContentObjective.Of(offer) ?? throw new InvalidOperationException($"the offer {parts[0]} has no content objective")).TestDefeat(Sim(), parts[1]);
            _defeatedOffer = offer;
        };
        // ms_offer_listed: 1 while the offer of the last ms_offer_defeat is still in an offer list of this system.
        Autotest.Fields["ms_offer_listed"] = () =>
            Missions.MissionArea.Offers(Sim()).Contains(_defeatedOffer ?? throw new InvalidOperationException("no ms_offer_defeat ran")) ? 1 : 0;
        // ms_accept <id>: accepts the first offer of the content mission in this system.
        Autotest.Commands["ms_accept"] = arg => Missions.MissionArea.AcceptOffer(Find(arg).Metatype);
        // ms_force <id> [nonebula]: ms_offer, then ms_accept (an outcome mission needs no accept).
        Autotest.Commands["ms_force"] = arg =>
        {
            if (Offer(arg) is { } plan) Missions.MissionArea.AcceptOffer(plan.Metatype);
        };
        // ms_focus: spec 2292, what a click on the line of the running content step shows (Missions.FocusStep: 0 none, 1 galaxy map,
        // 2 ship, 3 marker, 4 place).
        Autotest.Fields["ms_focus"] = () =>
        {
            var o = Objective();
            var game = Sim().RequireGame();
            return o.CurrentRun(Sim()) is { } run && run.Focus(o.Context(o.CurrentTrack, game)) is { } f ? (int)Missions.MissionFocus.Step(game, f) : 0;
        };
        // ms_age <minutes>: the newest content mission's offer becomes older (a growing chance rises).
        Autotest.Commands["ms_age"] = arg => Objective().Age(double.Parse(arg, CultureInfo.InvariantCulture) * 60.0);
        // ms_when hit|miss [outcome]: the side and outcome of the next roll of any content mission.
        Autotest.Commands["ms_when"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool hit = parts[0] switch { "hit" => true, "miss" => false, _ => throw new InvalidOperationException("ms_when hit|miss [outcome]") };
            Autotest.RequireRun().Test.ContentForced = (hit, parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0);
        };
        // ms_clock <seconds>: single player. Adds seconds to the clock of the running step (a Stay: its held time).
        Autotest.Commands["ms_clock"] = arg =>
        {
            var o = Objective();
            var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
            run.AddClock(o.Context(o.CurrentTrack, Sim().RequireGame()), double.Parse(arg, CultureInfo.InvariantCulture));
        };
        // ms_raiders: live ships of the newest content mission's raiders (its waves) that are enemies of every human player.
        Autotest.Fields["ms_raiders"] = () =>
        {
            var o = Objective();
            var sim = Sim();
            var humans = sim.RequireGame().HumanPlayersIndexes;
            return o.RaidAllegiance == 0 ? 0 : Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i])
                .Count(s => !s.IsJunk && s.Metadata.PlayerIndex == o.RaidAllegiance && humans.All(h => sim.Mode.AreEnemies(s.Metadata.PlayerIndex, h)));
        };
        // Spec 141. ms_earned: the share that leaving the newest content mission now keeps. ms_leave: a click on its leave line, as a player
        // clicks it (it opens the confirm dialog; "jw_answer yes|no" presses its buttons). ms_leave_now: the confirmed leave as the MP input.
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
        // ms_step: single player. Finishes the running step the way a player would: flies the ship to the place, or removes the ships to defeat.
        Autotest.Commands["ms_step"] = _ => Objective().TestStep(Sim());
        // ms_defeat <spawn>: single player. Removes the loaded ships of a spawn of the newest content mission (also a vanilla Defeat step's target).
        Autotest.Commands["ms_defeat"] = arg => Objective().TestDefeat(Sim(), arg);
        // ms_always on|off: every content board offer spawns in each system that generates from now on (its gates still hold).
        Autotest.Commands["ms_always"] = arg => ContentRuntime.AlwaysOffer = arg.Trim() switch
        {
            "on" => true,
            "off" => false,
            _ => throw new InvalidOperationException("ms_always on|off"),
        };
        // ms_use <id>: later ms_* commands and fields act on the newest accepted mission with this content ID ("any": the newest of all).
        Autotest.Commands["ms_use"] = arg =>
        {
            _use = arg.Trim() == "any" ? null : Find(arg).Handle.FullId;
            _last = null;
            Objective();
        };
        // ms_goto [distance | inward distance]: every player ship goes to the running step's place, or this much farther on +X (spec 1851:
        // an escort comes to the players), or this much from it toward the system center (spec 2443: out of its live range). It does not
        // finish the step.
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
            // Every player ship in a row from 400 beside the place, like the escort tests always placed them (co-op: "mp ms_goto").
            Missions.MissionArea.TeleportPlayers(at);
        };
        // ms_shadow <distance>: single player. Every sim tick the player ships go this far beside the running step's ship, across its route,
        // out of gun range and inside its live range, and the ships of the step's spawn take no damage (a hostile convoy that local ships
        // could kill), so the step runs its whole way (spec 2446). ms_shadow 0 stops.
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
                // The lead's place also in stasis, so the players wake the ships again if they froze.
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
                    // A clear spot only when the ship moved off it: a rock of the belt can lie there.
                    if (s.DetWorldCenter.DistanceTo(spot) > 150f) spot = Autotest.ClearSpotNear(sim, spot, 0f, s.WorldBoundingRadius);
                    Autotest.Teleport(s, spot);
                }
            });
            game.EventHub.Tick += _shadow; // guard: _shadow is Errors.Guarded above
        };
        // ms_mark: remembers the distance of the running step's ship to where it goes; ms_progress: how much closer it is since then.
        Autotest.Commands["ms_mark"] = _ => _markedDist = Measure("dist");
        Autotest.Fields["ms_progress"] = () => _markedDist - Measure("dist");
        // ms_m_<measure>: a measure of the running step of the newest content mission (StepRun.Measure: held, done, fired, ...).
        Autotest.FieldPrefixes["ms_m_"] = name =>
        {
            var o = Objective();
            var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
            return run.MeasureOf(o.Context(o.CurrentTrack, Sim().RequireGame()), name)
                ?? throw new InvalidOperationException($"{o.Content}: the running step {run.GetType().Name} has no measure '{name}'");
        };
        // ms_ships_<spawn>: every ship that a spawn of the newest content mission ever had, dead ones too (each wave adds its ships).
        Autotest.FieldPrefixes["ms_ships_"] = spawn => Objective().TestSpawn(spawn).Ships.Count;
        // ms_offers_<id>: offers of one content mission in this system.
        Autotest.FieldPrefixes["ms_offers_"] = id => Missions.MissionArea.Offers(Sim()).Count(m => m.MetatypeID.ToString() == Find(id).Metatype);
        // ms_active_<id>: accepted missions of one content ID that run.
        Autotest.FieldPrefixes["ms_active_"] = id => Autotest.RequireRun().Mode.Missions.Count(m => m.MetatypeID.ToString() == Find(id).Metatype && m.Completion == CompletionState.InProgress);
        // ms_ready: a player answers "Ready" to the ship of the running Meet step (the shared choice input; in co-op "as 1 ms_ready").
        Autotest.Commands["ms_ready"] = _ =>
        {
            var o = Objective();
            if (o.CurrentRun(Sim()) is not MeetRun meet) throw new InvalidOperationException($"{o.Content}: no ship waits for the players");
            meet.PickReady(o.Context(o.CurrentTrack, Sim().RequireGame()));
            Autotest.Wait(2);
        };
        // Spec 2637. ms_order <n>: order n of the running step of the newest content mission, as a click sends it. ms_orders: its enabled orders.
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
        // Spec 141, 2637. ms_money_mark: keeps the money rewards of the newest content mission. ms_money_share: the money rewards now ÷ the kept ones.
        Autotest.Commands["ms_money_mark"] = _ => _markedMoney = RewardMoney();
        Autotest.Fields["ms_money_share"] = () => _markedMoney > 0 ? RewardMoney() / (double)_markedMoney : throw new InvalidOperationException("no money marked; run ms_money_mark first");
        // ms_within: the ship of the running Deliver step 500 inside its Within distance, the players next to it.
        Autotest.Commands["ms_within"] = _ => Deliver(out var c).PlaceWithin(c, 500f);
        // ms_lead <gap>: every player ship this far ahead of the ship of the running Deliver step, toward its destination.
        Autotest.Commands["ms_lead"] = arg => Deliver(out var c).LeadPlayers(c, float.Parse(arg, CultureInfo.InvariantCulture));
        // ms_advance <share>: the ship of the running Deliver step at this share of its route, the players next to it.
        Autotest.Commands["ms_advance"] = arg =>
        {
            Deliver(out var c).Advance(c, float.Parse(arg, CultureInfo.InvariantCulture));
            _markedDist = Measure("dist");
        };
        // ms_expire: the time limit of the newest content mission runs out now (vanilla TimeLimit, spec 2630).
        Autotest.Commands["ms_expire"] = _ =>
        {
            var limits = new List<TimeLimitObjective>();
            foreach (var o in (Objective().Mission ?? throw new InvalidOperationException("the content mission is not in the log")).Objectives) o.GetObjectives(limits);
            var limit = limits.FirstOrDefault(l => l.Completion == CompletionState.InProgress) ?? throw new InvalidOperationException("the content mission has no running time limit");
            limit.StartTime = Sim().LogicalTime - limit.Duration - 1.0;
            Autotest.Wait(2);
        };
        // ms_call: opens the real comms window from the acting player's ship nearest the running step's ship (then comms_click).
        Autotest.Commands["ms_call"] = _ =>
        {
            var game = Autotest.RequireRun().Game;
            var ship = StepShip(live: true);
            var own = OwnShipNear(ship);
            game.Gui.FloatingWindows.AddChild(new Cosmoteer.Modes.Career.Comms.CommWindow(game, own, ship));
            Autotest.Wait(1);
        };
        // ms_bring: the acting player's ship nearest the running step's ship goes next to it (sim; "as 1" in co-op), so that player can call it.
        Autotest.Commands["ms_bring"] = _ =>
        {
            var ship = StepShip(live: true);
            var own = OwnShipNear(ship);
            Autotest.Teleport(own, Autotest.ClearSpotNear(Sim(), ship.DetWorldCenter, ship.DetWorldBoundingCircle.Radius + own.DetWorldBoundingCircle.Radius + 150f, own.DetWorldBoundingCircle.Radius));
        };
        // ms_ship_wreck: a junk copy of the running step's ship ("Test wreck") at a clear spot next to it, for the scavenge check (spec 1337).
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
        // ms_diag <label>: one log line with the running step's ship, its order and speed, and the players' places.
        Autotest.Commands["ms_diag"] = arg =>
        {
            var o = Objective();
            var target = o.CurrentRun(Sim())?.StepShip(o.Context(o.CurrentTrack, Sim().RequireGame()));
            var ship = target is null ? null : Sim().Ships[target.ShipID];
            string players = string.Join(" ", Sim().Ships.HumanPlayerSignificantShips.Select(h => $"{h.DetWorldCenter}"));
            Log.Info($"AUTOTEST MS {arg} step={o.CurrentTrack.StepIndex} ship={ship?.Metadata.PlainShipName} at={target?.DetLocation()} cmd={(ship?.Commands.CurConfirmedCommand as Cosmoteer.Ships.Commands.MoveCommand)?.Location} speed={ship?.Physics.Body?.LinearVelocity.Length():0} players={players}");
        };
        // ms_heat_pay: the heat change of the newest content mission's heat pay (convoy cover, spec 36); ms_heat_pay_give gives it now.
        Autotest.Fields["ms_heat_pay"] = () => HeatPay().Sum(r => r.Heat);
        Autotest.Commands["ms_heat_pay_give"] = _ => { foreach (var r in HeatPay()) r.GiveReward(Autotest.RequireRun().Game); };
        // Screenshots only. ms_route_dots: small target area rings every 400 along the straight route of the running step's ship.
        // ms_route_encounters: a small red ring on each encounter near that route (spec 1890). ms_route_camera: the camera on the route.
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
        // ms_area_off: the largest distance from the area of a vanilla defeat to the place of its area spawn (C3: the same pass). 0: all match.
        Autotest.Fields["ms_area_off"] = () =>
        {
            var o = Objective();
            var plan = o.Plan ?? throw new InvalidOperationException($"{o.Content}: no plan");
            return o.VanillaDefeats(plan).Where(x => x.Node.Defeat.Area is not null)
                .Select(x => (x.Objective.POIDoodadID is { } id && Sim().Doodads[id] is { } poi ? poi.Location : throw new InvalidOperationException($"{o.Content}: a defeat without a live area"))
                    .DistanceTo(o.SpawnOf(x.Node.Defeat.Area!).Location))
                .DefaultIfEmpty(-1).Max();
        };
        // Spec 2292: the galaxy map marks the mission's system, the system map shows its area, and the players are in its system.
        Autotest.Fields["ms_galaxy"] = () => Objective() is var o && o.GetFirstMapNode(Sim().RequireGame()) is { } node && o.IsMapNodeAssociated(node) ? 1 : 0;
        Autotest.Fields["ms_area"] = () => Objective().GetAreaLocation(Sim().RequireGame()) is null ? 0 : 1;
        Autotest.Fields["ms_here"] = () => Autotest.RequireRun().Game.CurrentMapNode.UniqueID == Objective().NodeId ? 1 : 0;
        // ms_claim: single player. The running step's ship becomes a wreck, the game culls its crew (issue 350), and the first player's
        // crew claim it (the capture path through crew, spec 135).
        Autotest.Commands["ms_claim"] = _ =>
        {
            var ship = StepShip(live: true);
            Sim().Mode.SetReducedShipAllegiance(ship, -3, -1);
            SimQueries.CullHomeless(ship);
            ship.Metadata.PlayerIndex = Autotest.RequireRun().Game.HumanPlayersIndexes[0];
            Autotest.Wait(2);
        };
        // ms_surrender: the running step's ship surrenders to the players (they accepted in comms).
        Autotest.Commands["ms_surrender"] = _ =>
        {
            ((Cosmoteer.Modes.Career.CareerSimModeManager)Sim().Mode).SurrenderedAIs.Add(StepShip(live: true).UniqueID);
            Autotest.Wait(1);
        };
        // Spec 1108, the mission part of the running step (a Recover). ms_part_break: the part breaks. ms_part_cut: every part next to it
        // breaks, so it floats off as its own piece, like a cut. ms_part_salvage: salvage damage until it goes, like a salvage beam
        // (vanilla DamageType.Salvage).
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
        // ms_camera <size>: the camera on the place of the running step (ms_goto's place), for screenshots. UI only.
        Autotest.Commands["ms_camera"] = arg =>
        {
            var o = Objective();
            var at = o.CurrentRun(Sim())?.Where(o.Context(o.CurrentTrack, Sim().RequireGame())) ?? throw new InvalidOperationException($"{o.Content}: the running step has no place");
            Autotest.Commands["camera"](string.Create(CultureInfo.InvariantCulture, $"{at.X} {at.Y} {arg.Trim()}"));
        };
        // ms_markers: live markers of the newest content mission (spec 2671).
        Autotest.Fields["ms_markers"] = () => Objective().Spawns.Sum(s => s.Markers.Count(id => Sim().Doodads[id] is not null));
        // ms_line: logs the objective line of the newest content mission.
        Autotest.Commands["ms_line"] = _ =>
        {
            var game = Autotest.RequireRun().Game;
            var lines = new List<Objective.DisplayLine>();
            Objective().CurrentTrack.GetDisplayLinesImpl(lines, game, CompletionState.InProgress);
            Log.Info($"AUTOTEST content line: '{(lines.Count > 0 ? lines[0].Text.Text : "")}'");
        };
    }

    static SimRoot Sim() => Autotest.RequireRun().Game.Sim;

    /// <summary>content_list: the offer kind, its list, and for a board offer its roll, chance and sector gates. "-" is none.</summary>
    static string ListOffer(Offer offer, Tunables t) => offer switch
    {
        BoardOffer b => string.Create(CultureInfo.InvariantCulture,
            $"offer=board roll={b.Roll} list={b.List} chance={b.Chance(t):0.###} needs={b.Sector?.Value ?? "-"} notIn={(b.NotIn.Count == 0 ? "-" : string.Join(",", b.NotIn.Select(f => f.Value)))}"),
        FromOutcomeOffer { Slot: null } o => $"offer=outcome list={o.List}",
        FromOutcomeOffer o => $"offer=slot list={o.List}",
        StageOffer => "offer=stage",
        _ => throw new InvalidOperationException($"content_list: no text for the offer {offer.GetType().Name}"),
    };

    /// <summary>content_list: the summed money, fame and reputation factors of the mission's pay, and 1 when it pays convoy cover.</summary>
    static string ListPay(IReadOnlyList<PayDef> pay, Tunables t) => string.Create(CultureInfo.InvariantCulture,
        $"money={pay.OfType<MoneyPay>().Sum(p => p.Factor(t)):0.###} fame={pay.OfType<FamePay>().Sum(p => p.Factor(t)):0.###} " +
        $"rep={pay.OfType<ReputationPay>().Sum(p => p.Factor):0.###} cover={pay.OfType<EscortCoverPay>().Count()}");

    static (Halfling.Geometry.Vector2 From, Halfling.Geometry.Vector2 To) RouteNow()
    {
        var o = Objective();
        return o.CurrentRun(Sim())?.Route(o.Context(o.CurrentTrack, Sim().RequireGame())) ?? throw new InvalidOperationException($"{o.Content}: the running step has no route");
    }

    /// <summary>The live ship of the newest content mission's running step.</summary>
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

    /// <summary>The acting player's ship nearest a ship that takes crew orders: its comms must reach the ship.</summary>
    static Cosmoteer.Ships.Ship OwnShipNear(Cosmoteer.Ships.Ship ship)
    {
        int player = Autotest.ActingPlayerIndex;
        return Sim().Ships.HumanPlayerSignificantShips.Where(s => s.Commands.CanExecuteCrewCommandsFrom(player))
            .OrderBy(s => s.DetWorldCenter.DistanceSquaredTo(ship.DetWorldCenter)).ThenBy(s => s.UniqueID).FirstOrDefault()
            // A ship takes crew orders only while it has crew (vanilla CanExecuteCrewCommandsFrom), so the message names the crew.
            ?? throw new InvalidOperationException("no own ship that takes crew orders");
    }

    static IEnumerable<Missions.HeatReward> HeatPay() =>
        (Objective().Mission ?? throw new InvalidOperationException("the content mission is not in the log")).Rewards.OfType<Missions.HeatReward>();

    /// <summary>The running Deliver step of the newest content mission.</summary>
    static DeliverRun Deliver(out StepContext context) => RunOf<DeliverRun>(out context);

    /// <summary>Tests: the running step of the newest content mission, of the kind.</summary>
    internal static T RunOf<T>(out StepContext context) where T : StepRun
    {
        var o = Objective();
        context = o.Context(o.CurrentTrack, Sim().RequireGame());
        return o.CurrentRun(Sim()) as T ?? throw new InvalidOperationException($"{o.Content}: the running step is no {typeof(T).Name}");
    }

    /// <summary>Tests: the miner of the newest content mission (its <see cref="MinerSpawn"/>), with its field and ore, in any step.</summary>
    internal static (Cosmoteer.Modes.Career.Missions.Objectives.ObjectiveTargetShip Ship, Halfling.Geometry.Circle Field, Cosmoteer.Data.ID<Cosmoteer.Resources.ResourceRules> Ore) Miner()
    {
        var o = Objective();
        var plan = o.Plan ?? throw new InvalidOperationException($"{o.Content}: the content is gone or changed");
        var spawn = plan.OfferSpawns.SingleOrDefault(s => s.Required is MinerSpawn) ?? throw new InvalidOperationException($"{o.Content}: the mission has no miner");
        var (field, ore) = ContentMining.FieldOf(o.SpawnOf(((MinerSpawn)spawn.Required).Field));
        return (o.SpawnOf(spawn).Ships.Single(), field, ore);
    }

    /// <summary>Tests: the allegiance of the newest content mission's raiders; 0 before its first wave or raid.</summary>
    internal static int RaiderAllegiance() => Objective().RaidAllegiance;


    /// <summary>The newest content objective that a test command saw. A mission that pays at the site leaves the log when it ends.</summary>
    static ContentObjective? _last; // static-state: autotest handle to latest content objective

    static Cosmoteer.Modes.Career.Missions.Mission? _lastMission; // static-state: autotest handle to latest content objective

    static double _markedDist; // static-state: autotest distance baseline
    static int _markedMoney; // static-state: autotest money baseline

    /// <summary>The money rewards of the newest content mission (vanilla MoneyReward only, no contract bonus).</summary>
    static int RewardMoney() => (Objective().Mission ?? throw new InvalidOperationException("no content mission"))
        .Rewards.OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>().Sum(r => r.Money);
    static EventHandler<SimRoot>? _shadow;
    static Cosmoteer.Modes.Career.Missions.Mission? _defeatedOffer; // static-state: autotest handle to defeated offer

    static double Measure(string name)
    {
        var o = Objective();
        var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
        return run.MeasureOf(o.Context(o.CurrentTrack, Sim().RequireGame()), name) ?? throw new InvalidOperationException($"{o.Content}: the running step has no measure '{name}'");
    }

    /// <summary>The content ID that ms_use picked, or null for any.</summary>
    static string? _use; // static-state: autotest mission selector filter

    /// <summary>The newest accepted content objective of the picked ID.</summary>
    static ContentObjective? Newest(bool running = false)
    {
        var found = new List<ContentObjective>();
        foreach (var m in Autotest.RequireRun().Mode.Missions)
            foreach (var o in m.Objectives) o.GetObjectives(found);
        return found.LastOrDefault(o => (_use is null || o.Content == _use) && (!running || o.StepsState == CompletionState.InProgress));
    }

    static ContentObjective Objective()
    {
        // A mission whose steps run wins (not one that only waits for its pay); else the last one stays, also after it ended and left
        // the log (a failed mission leaves at once).
        _last = Newest(running: true) is { } running ? running
            : _last ?? Newest() ?? throw new InvalidOperationException(_use is null ? "no accepted content mission" : $"no accepted content mission {_use}");
        _lastMission = _last.Mission ?? _lastMission;
        return _last;
    }

    /// <summary>
    /// Spec 2678: ms_loot_&lt;hulk kind&gt; (the loot hulls of that kind in this system) and ms_loot_cargo_&lt;hulk kind&gt; (the units of
    /// their value cargo). Added after the rules load, because the hulk kinds are rules.
    /// </summary>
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

    /// <summary>ms_offer: spawns the offer of a content mission. Returns the plan of a board offer, which waits for the accept.</summary>
    static ContentRuntime.MissionPlan? Offer(string arg)
    {
        var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var plan = Find(parts[0]);
        bool outcome = plan.Definition.Offer is FromOutcomeOffer;
        // As a page outcome runs it (EventRunner.Spawn): at the human ship.
        var root = outcome ? Core.SimQueries.AnchorShip(Sim())?.DetWorldCenter ?? throw new InvalidOperationException("no working human ship") : default;
        ContentRuntime.SpawnOffer(Sim(), plan, new FastRand(Sim().Rand.UInt64()), root, anyNebula: parts is [_, "nonebula"]);
        return outcome ? null : plan;
    }

    /// <summary>A mission by its full ID or its short ID.</summary>
    static ContentRuntime.MissionPlan Find(string id) =>
        ContentRuntime.TryPlan(id) ?? ContentRuntime.All.SingleOrDefault(p => p.Handle.Id == id) ?? throw new InvalidOperationException($"no content mission '{id}'");

    /// <summary>After the game applies the mods to its rules and after the ship designs (spec 2652), before anything reads the rules hash.</summary>
    [HarmonyPatch(typeof(Assets), nameof(Assets.ApplyPostLoadMods))]
    [HarmonyPriority(Priority.Low)]
    static class AfterRulesPatch
    {
        static void Postfix()
        {
            if (!Activation.IsModEnabled()) return;
            try
            {
                ContentRuntime.LoadAll();
                AddLootFields();
            }
            catch (Exception ex)
            {
                ContentRuntime.Problems.Add($"error: loading the mission content failed: {ex.Message}");
                Errors.Report("content", $"loading the mission content failed: {ex.Message}", ex);
            }
        }
    }
}
