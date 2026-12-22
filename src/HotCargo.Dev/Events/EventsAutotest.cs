using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Halfling.Random;
using Halfling.Geometry;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Hunters;
using HotCargo.Missions;
using HotCargo.Tech;

namespace HotCargo.Events;

/// <summary>Autotest commands and fields of the Events area. Test only.</summary>
internal static class EventsAutotest
{
    static void SendPick(string arg, bool select)
    {
        var run = RequireRun();
        var p = run.State.Events.Pending ?? throw new InvalidOperationException("no pending event");
        var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int index = Int(parts[0]) - 1;
        var options = EventRunner.OptionsOf(run, EventLibrary.Get(p.EventId), p.Serial);
        if (index < 0 || index >= options.Length) throw new InvalidOperationException($"event {p.EventId} has no option {index + 1}");
        int steps = parts.Length > 1 ? Int(parts[1]) : options[index].MinSteps;
        MultiChoice.DraftSender.Toggle(run, EventsMultiDomain.Name, p.Serial, index, select, steps);
        Autotest.Wait(1);
    }

    static Run RequireRun() => Autotest.RequireRun();

    /// <summary>The fleet's tech and money at the first page_smoke (spec 2665).</summary>
    static (int Tech, int Money)? _smokeFleet; // static-state: autotest content smoke fleet baseline

    /// <summary>
    /// Spec 2665: the carrier of a page in the smoke test, the way its trigger gives it. A page with a Carrier spawn gets it from Open
    /// (null here). A Station page, or a Hail page of a station or faction ship, opens on the nearest such ship. A follow-up page (the
    /// Next of an outcome) stays on the carrier of the page before it, so it gets that page's carrier; Spawned is true when this made it.
    /// Null: the system has no ship that the trigger needs.
    /// </summary>
    static (ObjectID? Id, bool Spawned)? SmokeCarrier(SimRoot sim, EventRules e, HashSet<string> after)
    {
        if (e.Carrier.Length > 0)
            return after.Count == 0 ? (null, false) : (EventHail.SpawnCarrier(sim, e, sim.Rand.UInt64()) ?? throw new InvalidOperationException($"page {e.ID}: no carrier spawned"), true);
        HailTarget? on = e switch
        {
            { Trigger: EventTrigger.Station } => HailTarget.Station,
            { Trigger: EventTrigger.Hail, HailTarget: HailTarget.Station or HailTarget.FactionShip } => e.HailTarget,
            _ => null,
        };
        if (on is { } target)
        {
            var caller = SimQueries.FirstHumanShip(sim) ?? throw new InvalidOperationException("no player ship");
            // A station can be in stasis (far from the players); a faction ship that is not a station must be live to answer.
            ObjectID? found = target == HailTarget.Station
                ? SimQueries.TaggedShips(sim, new ID<SimObjectSpawner>("trade_station")).Where(t => t.Live is null || EventHail.TargetOf(t.Live, caller) == target)
                    .OrderBy(t => t.Location.DistanceSquaredTo(caller.DetWorldCenter)).ThenBy(t => t.Id).Select(t => (ObjectID?)t.Id).FirstOrDefault()
                : Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i]).Where(s => EventHail.TargetOf(s, caller) == target)
                    .OrderBy(s => s.DetWorldCenter.DistanceSquaredTo(caller.DetWorldCenter)).ThenBy(s => s.UniqueID).Select(s => (ObjectID?)s.UniqueID).FirstOrDefault();
            return found is null ? null : (found, false);
        }
        after.Add(e.ID);
        var before = EventLibrary.InOrder.FirstOrDefault(x => !after.Contains(x.ID) && x.Choices.Any(c => c.Outcomes.Any(o => o.Next == e.ID)));
        return before is null ? (null, false) : SmokeCarrier(sim, before, after);
    }
    static SimRoot RequireSim() => RequireRun().Game.Sim ?? throw new InvalidOperationException("no sim");
    static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);

    static readonly Dictionary<string, double> Marks = new(StringComparer.OrdinalIgnoreCase); // static-state: autotest gauge mark map

    /// <summary>The serial of the page that was pending at the last ev_mark. 0: none.</summary>
    internal static int MarkedSerial; // static-state: autotest marked pending event serial

    internal static void Register()
    {
        // Off the Books test fields (spec 1809): 1 while a meet runs, the meet's price per crate, the fence live.
        Autotest.Fields["ob_meet"] = () => RequireRun().State.Events.OffBooks is null ? 0 : 1;
        Autotest.Fields["ob_price"] = () => RequireRun().State.Events.OffBooks?.PricePerCrate ?? 0;
        Autotest.Fields["ob_last_price"] = () => OffBooks.LastPrice;
        Autotest.Fields["ob_fence"] = () => RequireRun().State.Events.OffBooks?.Fence is { } f && RequireSim().Ships[f] is not null ? 1 : 0;
        // event <id>: opens the event now, replacing any pending page. Test only (single player, from a frame).
        // ev_try_open <id>: opens the event like a trigger does; ev_opened is 1 when it opened (spec 1813: a carrier event needs a working ship).
        Autotest.Commands["ev_try_open"] = arg => _opened = EventRunner.Open(RequireRun(), RequireSim(), EventLibrary.Get(arg.Trim()), lead: "") ? 1 : 0;
        Autotest.Fields["ev_opened"] = () => _opened;
        Autotest.Commands["event"] = arg =>
        {
            var run = RequireRun();
            if (!EventRunner.Open(run, RequireSim(), EventLibrary.Get(arg), lead: "")) throw new InvalidOperationException($"event {arg} did not open (no working player ship for its carrier)");
            Autotest.Wait(1);
        };
        // choose <choice number | last> [outcome number]: without an outcome it sends the MP input like the dialog does and rolls.
        // With an outcome it applies that outcome directly, for exact effect checks.
        Autotest.Commands["choose"] = arg =>
        {
            var run = RequireRun();
            var p = run.State.Events.Pending ?? throw new InvalidOperationException("no pending event");
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int choice = parts[0] == "last" ? EventLibrary.Get(p.EventId).Choices.Length - 1 : Int(parts[0]) - 1;
            if (parts.Length > 1) EventRunner.Choose(run, RequireSim(), run.Game.LocalPlayerIndex, p.Serial, choice, Int(parts[1]) - 1); // determinism: autotest command acting as local player
            else run.Game.NetManager.EnqueueInput(EventsChoiceDomain.Pick(p.Serial, choice));
            Autotest.Wait(2);
        };
        // page_smoke <id> (spec 2665, the game test content-smoke): opens the page once for each outcome of each choice and applies that
        // outcome. Before each try the fleet gets back the tech and money that it had at the first page_smoke, so the needs of a choice
        // depend on the page and not on the pages before it. A callback page first gets a memory of its kind; a page gets its carrier
        // the way its trigger gives it (SmokeCarrier). Each try closes the pages that it left and removes a carrier that it spawned. An
        // exception fails with the page, the choice and the outcome. Not covered here, with the reason in the log: a page whose research
        // offer cannot be built now, a choice whose needs the fleet does not meet, and an outcome that acts on a running hand-over
        // (spec 1118: its mission's hand-over step runs it).
        Autotest.Commands["page_smoke"] = arg =>
        {
            var run = RequireRun();
            var sim = RequireSim();
            var e = EventLibrary.Get(arg.Trim());
            var player = run.Game.GetPlayerState(run.Game.LocalPlayerIndex, deterministic: true); // determinism: autotest command acting as local player
            _smokeFleet ??= (Vaults.CountFleetTech(sim), player.Money);
            if (!ResearchOffers.Possible(run, e.Offer, run.CurrentTier, EventRunner.CurrentTechValue(run)))
            {
                Log.Info($"AUTOTEST CONTENT SMOKE not covered: page {e.ID}: its research offer cannot be built now");
                return;
            }
            for (int c = 0; c < e.Choices.Length; c++)
                for (int o = 0; o < e.Choices[c].Outcomes.Length; o++)
                {
                    if (e.Choices[c].Outcomes[o] is { HandOver: true } or { ContactTurns: not ContactReaction.None })
                    {
                        Log.Info($"AUTOTEST CONTENT SMOKE not covered: page {e.ID} choice {c + 1} outcome {o + 1}: it needs a running hand-over");
                        continue;
                    }
                    var (tech, money) = _smokeFleet.Value;
                    if (Vaults.CountFleetTech(sim) < tech) Vaults.Add(sim, tech - Vaults.CountFleetTech(sim));
                    if (player.Money < money) player.AddMoney(money - player.Money);
                    if (e.Recalls != MemoryKind.None)
                        Memories.Record(run, e.Recalls, "Smoke Test", sim.MapNode?.ControllingFaction?.ToString() ?? "", sim.MapNode?.Name ?? "", run.State.SectorIndex - 1);
                    if (SmokeCarrier(sim, e, []) is not var (carrier, spawned))
                    {
                        Log.Info($"AUTOTEST CONTENT SMOKE not covered: page {e.ID}: this system has no ship that its trigger opens it on");
                        return;
                    }
                    if (!EventRunner.Open(run, sim, e, lead: "", carrier)) throw new InvalidOperationException($"page {e.ID} did not open (see the log line above)");
                    var p = run.State.Events.Pending ?? throw new InvalidOperationException($"page {e.ID} opened, but no page waits");
                    spawned |= carrier is null && p.Carrier is not null;
                    try
                    {
                        if (EventRunner.ChooseNow(run, sim, run.Game.LocalPlayerIndex, p.Serial, c, o) is { } unmet) // determinism: autotest command acting as local player
                            Log.Info($"AUTOTEST CONTENT SMOKE not covered: page {e.ID} choice {c + 1} outcome {o + 1}: the choice needs {unmet}");
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException($"page {e.ID} choice {c + 1} outcome {o + 1}: {ex.Message}", ex);
                    }
                    finally
                    {
                        EventRunner.ClosePages(run, "content smoke");
                        if (spawned && p.Carrier is { } id && sim.Ships[id] is { } ship) sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
                    }
                }
        };
        // answer: answers a page that the test did not pick (a random trigger), as a player does. A plain last choice is taken.
        // A last choice that submits options (spec 811) first gets the first option the player can select, at
        // its full amount. A page with no option to select fails: in play it could not be closed.
        Autotest.Commands["answer"] = _ =>
        {
            var page = CurrentView() ?? throw new InvalidOperationException("no event page");
            var last = page.Choices[^1];
            if (!last.Submit) { Autotest.Inject([$"choose {last.Index + 1}"]); return; }
            var option = page.Options.FirstOrDefault(o => o.Active)
                ?? throw new InvalidOperationException($"CHECK FAILED: {EventView.Plain(page.Title)} has no option to select, so its submit cannot close it");
            string steps = option.Slider is { } slider ? $" {slider.Max}" : "";
            Autotest.Inject([$"pick {option.Id + 1}{steps}", $"choose {last.Index + 1}"]);
        };
        Autotest.Commands["expectevent"] = arg =>
        {
            string actual = RequireRun().State.Events.Pending?.EventId ?? "none";
            Autotest.Check(actual == arg, $"pending event is {arg} (actual {actual})");
        };
        // waitevent <event id> [timeout seconds, default 20]: waits until that event is pending. Use it after "mp event": the event
        // starts in the sim some ticks after the line, later on a slow machine.
        Autotest.Commands["waitevent"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length is not (1 or 2)) throw new InvalidOperationException("waitevent needs: event id [timeout]");
            double timeout = parts.Length == 2 ? double.Parse(parts[1], CultureInfo.InvariantCulture) : 20;
            Autotest.WaitFor(() => RequireRun().State.Events.Pending?.EventId == parts[0], timeout, $"pending event {parts[0]}");
        };
        // expectchoice <choice number> enabled|disabled|hidden: checks the dialog view of the pending page for the local player.
        Autotest.Commands["expectchoice"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int index = Int(parts[0]) - 1;
            var page = CurrentView() ?? throw new InvalidOperationException("no event page");
            var c = page.Choices.FirstOrDefault(v => v.Index == index);
            string actual = c is null ? "hidden" : c.Enabled ? "enabled" : "disabled";
            Autotest.Check(actual == parts[1], $"choice {index + 1} is {parts[1]} (actual {actual}: {EventView.Plain(c?.Text ?? "")})");
        };
        // pick <option number> [steps]: selects a page option in the shared draft, as a row click
        // does (the multiselect MP input, spec 810). Steps default to the option's minimum. A real player action: no "mp" in co-op.
        Autotest.Commands["pick"] = arg => SendPick(arg, select: true);
        // expectoption <option number> enabled|disabled|hidden|selected: checks the option row of the pending page.
        Autotest.Commands["expectoption"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int index = Int(parts[0]) - 1;
            var page = CurrentView() ?? throw new InvalidOperationException("no event page");
            var o = page.Options.FirstOrDefault(v => v.Id == index);
            string actual = o is null ? "hidden" : o.Selected ? "selected" : o.Active ? "enabled" : "disabled";
            Autotest.Check(actual == parts[1], $"option {index + 1} is {parts[1]} (actual {actual}: {EventView.Plain(o?.Text ?? "")})");
        };
        Autotest.Commands["expectflag"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool has = RequireRun().State.Events.Flags.Contains(parts[0]);
            Autotest.Check(has == (parts[1] == "1"), $"flag {parts[0]} is {parts[1]} (actual {(has ? 1 : 0)})");
        };
        // Callbacks (spec 2500 to 2509). ev_memories: memories in the run. ev_memory_kind: the kind of the newest one (MemoryKind as a
        // number, 0 = none). ev_recall_kind: the kind that the pending page recalls (0 = none). ev_recall_named: 1 when the pending page's
        // carrier carries the name of the recalled ship.
        // ev_join_price: the join price of the pending page in credits (spec 2506), -1 without a join deal.
        Autotest.Fields["ev_join_price"] = () => RequireRun().State.Events.Pending?.JoinPrice ?? -1;
        Autotest.Fields["ev_memories"] = () => RequireRun().State.Events.Memories.Count;
        Autotest.Fields["ev_memory_kind"] = () => (int)(RequireRun().State.Events.Memories.LastOrDefault()?.Kind ?? MemoryKind.None);
        Autotest.Fields["ev_recall_kind"] = () => (int)(RequireRun().State.Events.Pending?.Recall?.Kind ?? MemoryKind.None);
        Autotest.Fields["ev_recall_named"] = () => RequireRun().State.Events.Pending is { Recall: { } m, Carrier: { } c }
            && RequireSim().Ships[c]?.Metadata.PlainShipName == m.Ship ? 1 : 0;
        // ev_callback_chance <event id | all> <chance>: changes the CallbackChance of a callback in the loaded rules (all: every callback),
        // so a test does not hang on a roll. Test only; use "mp" in co-op.
        Autotest.Commands["ev_callback_chance"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            float chance = float.Parse(parts[1], CultureInfo.InvariantCulture);
            var targets = parts[0] == "all" ? EventLibrary.InOrder.Where(e => e.Recalls != MemoryKind.None).ToList() : [EventLibrary.Get(parts[0])];
            foreach (var e in targets)
                e.CallbackChance = e.Recalls != MemoryKind.None ? chance : throw new InvalidOperationException($"{e.ID} is not a callback");
        };
        // ev_remember <MemoryKind> [sectors ago, default 1] [ship name, default "Test Ship"]: records a memory of that ship in this
        // system. Test only.
        Autotest.Commands["ev_remember"] = arg =>
        {
            var parts = arg.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            var run = RequireRun();
            var kind = Enum.Parse<MemoryKind>(parts[0]);
            int ago = parts.Length > 1 ? Int(parts[1]) : 1;
            string ship = parts.Length > 2 ? parts[2] : "Test Ship";
            // The faction that controls the system, as a spared faction ship of this system has.
            string faction = RequireSim().MapNode?.ControllingFaction?.ToString() ?? "";
            Memories.Record(run, kind, ship, faction, RequireSim().MapNode?.Name ?? "", run.State.SectorIndex - ago);
        };
        // expecttagged <spawn tag> <op> <count>: live and stasis ships with the tag, for spawn outcomes.
        Autotest.Commands["expecttagged"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Autotest.Fields[$"tagged_{parts[0]}"] = () => Tagged(RequireSim(), parts[0]);
            Autotest.Commands["expect"]($"tagged_{parts[0]} {parts[1]} {parts[2]}");
        };
        // eventview: logs the page that the dialog shows now, as plain text.
        Autotest.Commands["eventview"] = _ =>
        {
            var page = CurrentView();
            if (page is null) { Log.Info("AUTOTEST EVENT VIEW: none"); return; }
            var r = RequireRun();
            Log.Info($"AUTOTEST EVENT VIEW {page.Key} (money {r.Game.GetPlayerState(r.Game.LocalPlayerIndex, deterministic: true).Money:n0}): {page.Title}\n{EventView.Plain(page.Body)}"); // determinism: autotest log line reads local player money
            foreach (var c in page.Choices) Log.Info($"  [{(c.Enabled ? "x" : " ")}] {EventView.Plain(c.Text)}");
        };
        // eventviewall: builds the view of every event page with the current fleet, to catch content and text errors.
        Autotest.Commands["eventviewall"] = _ =>
        {
            var run = RequireRun();
            var sim = RequireSim();
            foreach (var e in EventLibrary.InOrder)
            {
                // The goods page (spec 2384) takes its option from an open goods hand-over, so it renders only at one.
                if (e.Options.Any(o => o.Resource == OptionRules.HandOverResource)) continue;
                // A join deal (spec 2506) comes from the page's memory, so it renders only on a callback page (test events-callbacks).
                if (e.JoinDeal) continue;
                var p = new PendingEvent { EventId = e.ID, Serial = 0, Tier = run.CurrentTier, TechValue = EventRunner.CurrentTechValue(run) };
                var page = EventView.Pending(run, sim, p, run.Game.LocalPlayerIndex); // determinism: autotest log line renders local event view
                Log.Info($"AUTOTEST EVENT {e.ID} ({e.Trigger}): {page.Title}\n{EventView.Plain(page.Body)}");
                foreach (var c in page.Choices) Log.Info($"  [{(c.Enabled ? "x" : " ")}] {EventView.Plain(c.Text)}");
            }
            Autotest.Check(EventLibrary.InOrder.Count >= 10, $"{EventLibrary.InOrder.Count} events load and render");
        };
        // ev_mark: remembers money, heat, vault tech, fame, crew and every resource, for the fields ev_money_gain, ev_heat_gain,
        // ev_tech_gain, ev_fame_gain, ev_crew_gain and ev_res_<resource id>_gain. It also remembers the serial of the pending page,
        // for the field ev_answered and for "mpchoose marked".
        Autotest.Commands["ev_mark"] = _ =>
        {
            MarkedSerial = RequireRun().State.Events.Pending?.Serial ?? 0;
            foreach (var (name, f) in Gauges()) Marks[name] = f();
            foreach (var (name, f) in Gauges()) Autotest.Fields[$"ev_{name}_gain"] = () => f() - Marks[name];
        };
        // ev_pause on|off: autotests do not pause on an event window (PauseOnEvent), so a windowed test runs on. "on" asks for the pause.
        Autotest.Commands["ev_pause"] = arg => RequireRun().Test.EventDialogPauseInAutotest = arg.Trim() switch
        {
            "on" => true, "off" => false, _ => throw new InvalidOperationException("ev_pause needs: on|off"),
        };
        // ev_set <EventsTunables field> <value>: changes a live tunable for this run. Test only.
        // ev_dismiss: the local player closes the result page of the last event choice (GUI only).
        Autotest.Commands["ev_dismiss"] = _ => EventDialog.DismissResult(RequireRun());
        Autotest.Commands["ev_set"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var t = RequireRun().T.Events;
            var field = typeof(EventsTunables).GetField(parts[0]) ?? throw new InvalidOperationException($"no Events tunable {parts[0]}");
            field.SetValue(t, Convert.ChangeType(parts[1], field.FieldType, CultureInfo.InvariantCulture));
        };
        // ev_arrive: runs the first-arrival hook without a jump (headless games cannot finish a jump).
        Autotest.Commands["ev_arrive"] = _ => EventRunner.OnSystemEntered(RequireRun(), firstVisit: true);
        // ev_signal: spawns a signal POI from the system generator group, 3,000 from the first player ship. ev_signal_goto flies there.
        Autotest.Commands["ev_signal"] = _ => SpawnSignal();
        // ev_signal_next <event id>: the next trigger of that event's kind opens it, eligible or not (all machines in co-op: mp).
        Autotest.Commands["ev_signal_next"] = arg => RequireRun().Test.EventForcedPick = EventLibrary.Get(arg.Trim()).ID;
        // ev_signal_goto: moves each player ship to its own clear spot near the signal POI that the last ev_signal spawned (older signals
        // can remain). 600 out keeps the ships inside Events.SignalTriggerDistance (900) and clear of a signal wreck, which spawns on the
        // signal (Hulks.SpawnSignalWreck). At 300, with all ships on one point, wrecks and ships overlapped (mp:coop-economy, PC runs 2026-12-01).
        Autotest.Commands["ev_signal_goto"] = _ =>
        {
            var sim = RequireSim();
            var signal = (_signal is { } id ? sim.Doodads[id] : null)
                ?? throw new InvalidOperationException("the signal of the last ev_signal is gone (ev_signal first)");
            foreach (var s in sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).ToList())
                Autotest.Teleport(s, Autotest.ClearSpotNear(sim, signal.Location, 600f, s.WorldBoundingRadius, avoidHumanShips: true));
            Autotest.Wait(3);
        };
        // ev_tostation: moves the player ships to clear spots next to the nearest ship tagged trade_station (not any ship that trades).
        Autotest.Commands["ev_tostation"] = arg =>
        {
            var sim = RequireSim();
            var ships = sim.Ships.HumanPlayerSignificantShips.ToList();
            var tag = new ID<SimObjectSpawner>("trade_station");
            // Live or in stasis: after a teleport far away (for example to a signal), every station is in stasis.
            var station = SimQueries.TaggedShips(sim, tag).OrderBy(t => t.Location.DistanceSquaredTo(ships[0].DetWorldCenter)).ThenBy(t => t.Id).ToList() switch
            {
                [var first, ..] => first,
                [] => throw new InvalidOperationException("no trade station in this system"),
            };
            // A station in stasis has no known size; 1,200 clears a trade station and stays inside StationTriggerDistance.
            // ev_tostation <distance>: this far from the station's hull (from its center while it is in stasis).
            float offset = arg.Trim().Length > 0 ? (station.Live?.WorldBoundingRadius ?? 0f) + float.Parse(arg, CultureInfo.InvariantCulture)
                : station.Live is { } live ? live.WorldBoundingRadius + 300f : 1200f;
            // A clear spot: the first try is the station's +X side, as before; a ship parked there (a trader, a carrier) moves the player
            // ship to the next free spot instead of into a collision that can break a control room (CI full suites, #184).
            foreach (var s in ships)
            {
                Autotest.Teleport(s, Autotest.ClearSpotNear(sim, station.Location, offset + s.WorldBoundingRadius, s.WorldBoundingRadius));
                offset += 2 * s.WorldBoundingRadius + 100f;
            }
            Log.Info($"AUTOTEST moved next to station {station.Id} (live: {station.Live is not null})");
            Autotest.Wait(2);
        };
        // 1 while the sim is paused. Event dialogs must not pause headless test games.
        Autotest.Fields["ev_paused"] = () => RequireRun().Game.Sim.IsPaused.Confirmed ? 1 : 0;
        // expectneed <event id> met|unmet: checks the event-level need with the current fleet (the trigger condition).
        Autotest.Commands["expectneed"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var run = RequireRun();
            var e = EventLibrary.Get(parts[0]);
            var p = new PendingEvent { EventId = e.ID, Tier = run.CurrentTier, TechValue = EventRunner.CurrentTechValue(run), Heat = run.State.Heat };
            var unmet = EventModel.FirstUnmet(EventRunner.ToNeed(run, e.Need, p.Tier, p.TechValue),
                EventRunner.Snap(run, RequireSim(), run.Game.GetPlayerState(run.Game.LocalPlayerIndex, deterministic: true).Money, p.Tier, p.TechValue)); // determinism: autotest check reads local player money
            string actual = unmet is null ? "met" : "unmet";
            Autotest.Check(actual == parts[1], $"need of {e.ID} is {parts[1]} (actual {actual}{(unmet is null ? "" : $": {unmet}")})");
        };
        // expecteligible <event id> 1|0: whether a trigger could pick the event now (run limit, category limit, need).
        Autotest.Commands["expecteligible"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var run = RequireRun();
            var snap = EventRunner.Snap(run, RequireSim(), run.Game.GetPlayerState(run.Game.LocalPlayerIndex, deterministic: true).Money, // determinism: autotest check reads local player money
                run.CurrentTier, EventRunner.CurrentTechValue(run));
            bool eligible = EventRunner.Eligible(run, EventLibrary.Get(parts[0]), snap);
            Autotest.Check(eligible == (parts[1] == "1"), $"{parts[0]} eligible is {parts[1]} (actual {(eligible ? 1 : 0)})");
        };
        // Courier Job (spec 85, 1100 to 1103): offers in station lists, accept the first, fly to the contact, and the hand-over state.
        Autotest.Fields["ev_courier_offers"] = () => CourierOffers(RequireSim()).Count();
        // ev_courier_offer: the nearest live trade station offers the station-visit offers (the Courier Job) now, without the roll. Run it
        // with "mp" in co-op tests.
        Autotest.Commands["ev_courier_offer"] = _ =>
        {
            var sim = RequireSim();
            var at = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships");
            var station = sim.Ships.Where(s => s.HasTag(new ID<SimObjectSpawner>("trade_station"))).OrderBy(s => s.DetWorldCenter.DistanceSquaredTo(at)).ThenBy(s => s.UniqueID).FirstOrDefault()
                ?? throw new InvalidOperationException("no live trade station");
            (ContentOffers.StationVisited ?? throw new InvalidOperationException("the content station-visit offers are not bound"))(RequireRun(), sim, station, true);
        };
        // Accepts through the game's own accept input, as the comms window does, so the accept gate and the cargo load run (spec 1101).
        Autotest.Commands["ev_courier_accept"] = _ =>
        {
            var mission = CourierOffers(RequireSim()).Select(o => o.Mission).FirstOrDefault()
                ?? throw new InvalidOperationException("no Courier Job offer in this system");
            var station = CourierStation();
            _acceptedCourier = mission;
            RequireRun().Game.NetManager.EnqueueInput(new Cosmoteer.Modes.Career.Comms.CommMissionsTab.MPAcceptMissionInput(
                Cosmoteer.Modes.Career.Comms.CommMissionsTab.MissionSourceType.Ship, station, mission));
            Autotest.Wait(2);
        };
        // Spec 1119, the real comms UI, one frame apart (the window builds its tabs on its first frame):
        // ev_courier_ui open | tab | select | close: open the offer station's comms, show the missions tab, select the offer, close.
        // ev_accept_active is 1 while the tab's accept button reacts.
        Autotest.Commands["ev_courier_ui"] = arg =>
        {
            var game = RequireRun().Game;
            var station = CourierStation();
            Cosmoteer.Modes.Career.Comms.CommWindow.s_openWindows.TryGetValue(station, out var open);
            switch (arg.Trim())
            {
                case "open":
                    // Next to the offer's station, in comms range, then its comms window as a hail opens it.
                    var caller = SimQueries.FirstHumanShip(RequireSim()) ?? throw new InvalidOperationException("no player ship");
                    Autotest.Teleport(caller, station.DetWorldCenter + new Halfling.Geometry.Vector2(station.WorldBoundingRadius + caller.WorldBoundingRadius + 200f, 0));
                    game.Gui.FloatingWindows.AddChild(new Cosmoteer.Modes.Career.Comms.CommWindow(game, caller, station));
                    break;
                case "tab":
                    var window = open ?? throw new InvalidOperationException("no comms window with the station; ev_courier_ui open first");
                    window._tabs.TabsListBox.SelectedWidget = window._missionsTab ?? throw new InvalidOperationException("the station has no missions tab");
                    break;
                case "select":
                    var mission = CourierOffers(RequireSim()).Select(o => o.Mission).FirstOrDefault() ?? throw new InvalidOperationException("no Courier Job offer");
                    MissionsTab()._missionsPanel._missionItems[mission].IsSelected = true;
                    break;
                case "close":
                    if (open is not null) Cosmoteer.Game.Gui.Extensions.Unparent(open);
                    break;
                default: throw new InvalidOperationException("ev_courier_ui needs: open | tab | select | close");
            }
        };
        Autotest.Fields["ev_courier_ui_open"] = () => Cosmoteer.Modes.Career.Comms.CommWindow.s_openWindows.TryGetValue(CourierStation(), out _) ? 1 : 0;
        Autotest.Fields["ev_accept_active"] = () => MissionsTab()._acceptBtn.SelfInputActive ? 1 : 0;
        // The Courier Job that ev_courier_accept accepted last, also after it left the log: 1 done, 0 open, -1 failed, -2 none.
        Autotest.Fields["ev_courier_job"] = () =>
        {
            if (_acceptedCourier is not { } m) return -2;
            return HandOverStates(m).Single() switch { CompletionState.Completed => 1, CompletionState.Failed => -1, _ => 0 };
        };
        // The money reward of the latest Courier Job in the log, or -1.
        Autotest.Fields["ev_courier_pay"] = () => RequireRun().Mode.Missions.LastOrDefault(m => m.MetatypeID.Equals(CourierType))?.Rewards
            .OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>().Sum(m => m.Money) ?? -1;
        Autotest.Commands["ev_courier_pay_mark"] = _ =>
        {
            double at = Autotest.Fields["ev_courier_pay"]();
            if (at <= 0) throw new InvalidOperationException("no Courier Job pay to mark");
            Autotest.Fields["ev_courier_pay_ratio"] = () => Autotest.Fields["ev_courier_pay"]() / at;
        };
        // 1: the Courier Job's hand-over is done, 0: open, -1: failed, -2: no Courier Job in the log.
        Autotest.Fields["ev_courier_handover"] = () =>
        {
            var mission = RequireRun().Mode.Missions.LastOrDefault(m => m.MetatypeID.Equals(CourierType));
            if (mission is null) return -2;
            return HandOverStates(mission).Single() switch { CompletionState.Completed => 1, CompletionState.Failed => -1, _ => 0 };
        };
        // 1: the latest hand-over objective in the log (any mission) is done, 0: open, -1: failed, -2: none.
        // 1 while an open ship delivery arrived but waits for the players' crew to leave the ship (spec 2380).
        Autotest.Fields["ev_ship_wait"] = () => Content.HandOverRun.Running(RequireRun()).Any(x => x.Context.Def is Content.HandOverStep { Ship: not null } && x.Run.Block(x.Context) is not null) ? 1 : 0;
        // Spec 2384: ev_res_add <resource> <n>: n units of the resource into the human ships' storage (lowest ship ID first). Test only.
        Autotest.Commands["ev_res_add"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(parts[0]);
            int left = Int(parts[1]);
            foreach (var ship in Tech.Vaults.HumanShips(RequireSim()).OrderBy(sh => sh.UniqueID)) left -= ship.Resources.AddResources(rid, left, excludeConstructionSinks: true);
            if (left > 0) throw new InvalidOperationException($"no storage for {left} {rid}");
            Autotest.Wait(1);
        };
        // ev_goods_open: the players hail the contact of the latest open goods delivery and open its line (the shared page). Test only.
        Autotest.Commands["ev_goods_open"] = _ =>
        {
            var h = OpenGoods().LastOrDefault() ?? throw new InvalidOperationException("no open goods delivery");
            var contact = h.ContactShip.TargetShip ?? throw new InvalidOperationException("the goods contact is not live");
            EventHail.OpenLine(RequireRun(), RequireSim(), RequireRun().Game.LocalPlayerIndex, GoodsObjective.GoodsPage, contact.UniqueID); // determinism: autotest command opens comms for local player
            Autotest.Wait(1);
        };
        // ev_goods_supply: MinAmount of the latest open goods delivery's resource into the human ships' storage. Test only.
        Autotest.Commands["ev_goods_supply"] = _ =>
        {
            var h = OpenGoods().LastOrDefault() ?? throw new InvalidOperationException("no open goods delivery");
            var rid = h.ResourceType;
            int left = h.MinAmount;
            foreach (var ship in Tech.Vaults.HumanShips(RequireSim()).OrderBy(sh => sh.UniqueID)) left -= ship.Resources.AddResources(rid, left, excludeConstructionSinks: true);
            if (left > 0) throw new InvalidOperationException($"no storage for {left} {rid}");
            Autotest.Wait(1);
        };
        // ev_goods_pick: on the open goods page, selects the option with what the fleet holds, at most the units still open. Test only.
        Autotest.Commands["ev_goods_pick"] = _ =>
        {
            var run = RequireRun();
            var p = run.State.Events.Pending is { EventId: GoodsObjective.GoodsPage } page ? page : throw new InvalidOperationException("the goods page is not open");
            var h = OpenGoods().LastOrDefault() ?? throw new InvalidOperationException("no open goods delivery");
            int units = Math.Min(h.Remaining, HandOvers.FleetUnits(RequireSim(), HandOvers.Forms(h.ResourceType)));
            MultiChoice.DraftSender.Toggle(run, EventsMultiDomain.Name, p.Serial, 0, true, units);
            Autotest.Wait(1);
        };
        // ev_goods_text: the title and description of the latest open goods delivery's mission name its resource, its amount and its
        // contact, with every placeholder filled (spec 998, 2384; playtest 2026-11-30: "{resource_type} Procurement"). Test only.
        Autotest.Commands["ev_goods_text"] = _ =>
        {
            var h = OpenGoods().LastOrDefault() ?? throw new InvalidOperationException("no open goods delivery");
            var m = h.Job;
            var r = h.ResourceType.GetResourceRules();
            string title = EventView.Plain(m.Name.Text), desc = EventView.Plain(m.Description?.Text ?? "");
            Log.Info($"AUTOTEST goods text: \"{title}\" / \"{desc}\"");
            foreach (var text in new[] { m.Name.Text, m.Description?.Text ?? "" })
                Autotest.Check(Dev.InvariantsModel.TextProblem(text, xml: true) is null, $"goods text has no unfilled placeholder: {text}");
            Autotest.Check(title.Contains(r.NameKey.Text, StringComparison.OrdinalIgnoreCase), $"goods title names {r.NameKey.Text}: {title}");
            Autotest.Check(desc.Contains(r.GetPluralNameKey().Text, StringComparison.OrdinalIgnoreCase), $"goods description names {r.GetPluralNameKey().Text}: {desc}");
            Autotest.Check(desc.Contains($"{h.MinAmount}"), $"goods description names the amount {h.MinAmount}: {desc}");
            string contact = EventView.Plain(h.ContactShip.GetXmlTargetName(RequireSim()));
            Autotest.Check(desc.Contains(contact), $"goods description names the contact {contact}: {desc}");
        };
        Autotest.Fields["ev_goods_held"] = () => OpenGoods().LastOrDefault() is { Held: true } ? 1 : 0;
        // The least and the most units of the latest open goods delivery (spec 2384).
        Autotest.Fields["ev_goods_min"] = () => (OpenGoods().LastOrDefault() ?? throw new InvalidOperationException("no open goods delivery")).MinAmount;
        Autotest.Fields["ev_goods_max"] = () => (OpenGoods().LastOrDefault() ?? throw new InvalidOperationException("no open goods delivery")).MaxAmount;
        // The money reward of the latest goods delivery's mission (after the hand-over: what the amount pays).
        Autotest.Fields["ev_goods_reward"] = () =>
        {
            var found = new List<GoodsObjective>();
            foreach (Mission m in RequireRun().Mode.Missions) m.GetObjectives(found);
            return found.LastOrDefault()?.Mission?.Rewards.OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>().Sum(r => r.Money) ?? -1;
        };
        Autotest.Fields["ev_handover"] = () =>
            RequireRun().Mode.Missions.Cast<Mission>().SelectMany(HandOverStates).Select(s => (CompletionState?)s).LastOrDefault() switch
            {
                null => -2,
                CompletionState.Completed => 1,
                CompletionState.Failed => -1,
                _ => 0,
            };
        // ev_crew_remove <n>: takes n crew off the human ships (lowest ship ID first), so bunks are free. Test only.
        Autotest.Commands["ev_crew_remove"] = arg =>
        {
            var souls = Tech.Vaults.HumanShips(RequireSim()).OrderBy(sh => sh.UniqueID).SelectMany(sh => sh.Crew.Assigned)
                .Where(c => c.CarriedResource.Quantity == 0).Take(Int(arg)).ToList();
            foreach (var soul in souls) soul.Delete(killed: false);
            Autotest.Wait(1);
        };
        // ev_goto <tag>: moves the fleet next to the first ship with the tag, live or in stasis, junk included (a salvage capsule). Test only.
        Autotest.Commands["ev_goto"] = arg =>
        {
            var sim = RequireSim();
            var tag = new ID<SimObjectSpawner>(arg.Trim());
            // TaggedShips leaves live junk out, so a capsule that already left stasis is found here.
            var target = SimQueries.TaggedShips(sim, tag).FirstOrDefault();
            if (target == default && sim.Ships.Where(sh => sh.HasTag(tag)).OrderBy(sh => sh.UniqueID).FirstOrDefault() is { } junk)
                target = new(junk.UniqueID, junk.Metadata.PlayerIndex, junk.DetWorldCenter, junk);
            if (target == default) throw new InvalidOperationException($"no ship tagged {arg}");
            MoveNextTo(sim, target.Location, target.Live?.WorldBoundingRadius + 150f ?? 600f);
        };
        // ev_contact_goto: moves the fleet next to the contact of the first open hand-over (live or in stasis). Test only.
        Autotest.Commands["ev_contact_goto"] = _ =>
        {
            var h = OpenHandOvers().FirstOrDefault() ?? throw new InvalidOperationException("no open hand-over");
            var at = h.Contact.DetLocation() ?? throw new InvalidOperationException("the hand-over contact is not in this system");
            MoveNextTo(RequireSim(), at, h.Contact.TargetShip?.WorldBoundingRadius + 300f ?? 1200f);
        };
        // ev_deliver_ship: moves the delivered ship of the first open hand-over next to its contact, and the fleet beside it. Test only.
        Autotest.Commands["ev_deliver_ship"] = _ =>
        {
            var h = OpenHandOvers().FirstOrDefault(o => o.Ship is not null) ?? throw new InvalidOperationException("no open hand-over with a ship to deliver");
            var ship = RequireSim().Ships[h.Ship!.Value] ?? throw new InvalidOperationException("the ship to deliver is not live; run ev_goto on it first");
            var at = h.Contact.DetLocation() ?? throw new InvalidOperationException("the hand-over contact is not in this system");
            // The contact can be in stasis (no size known): 900 from its center clears a trade station and stays within DeliveryRadius.
            float offset = h.Contact.TargetShip?.WorldBoundingRadius + 300f ?? 900f;
            Autotest.Teleport(ship, at + new Vector2(offset + ship.WorldBoundingRadius, 0));
            MoveNextTo(RequireSim(), at, offset + 2 * ship.WorldBoundingRadius + 200f);
            // A contact that was in stasis loads now; place the ship again against its real hull.
            Autotest.WaitFor(() => h.Contact.TargetShip is not null, 15, "the hand-over contact is live", () =>
            {
                var contact = h.Contact.TargetShip!;
                Autotest.Teleport(ship, contact.WorldCenter + new Vector2(contact.WorldBoundingRadius + ship.WorldBoundingRadius + 300f, 0));
                Autotest.Wait(2);
            });
        };
        // ev_delivered_crew <n>: n > 0 puts n player crew on the delivered ship (it must be a player ship); 0 takes them all off. Test only.
        Autotest.Commands["ev_delivered_crew"] = arg =>
        {
            var h = OpenHandOvers().FirstOrDefault(o => o.Ship is not null) ?? throw new InvalidOperationException("no open hand-over with a ship to deliver");
            var ship = RequireSim().Ships[h.Ship!.Value] ?? throw new InvalidOperationException("the ship to deliver is not live");
            int n = Int(arg);
            if (n > 0) { if (ship.Crew.CreateCrewsAtRandomParts(n) != n) throw new InvalidOperationException($"{ship.Metadata.PlainShipName} has no room for {n} crew"); }
            else foreach (var soul in ship.Crew.Assigned.ToList()) soul.Delete(killed: false);
            Autotest.Wait(1);
        };
        // ev_take <tag> <resource>: moves the resource out of the live tagged ship's storage into the fleet, as crew carrying
        // salvage would. Fails when the ship holds none. Test only.
        Autotest.Commands["ev_take"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var tag = new ID<SimObjectSpawner>(parts[0]);
            // Junk too (a salvage capsule): TaggedShips leaves wrecks out.
            Ship? Live() => RequireSim().Ships.Where(sh => sh.HasTag(tag)).OrderBy(sh => sh.UniqueID).FirstOrDefault();
            // A ship that a teleport brought into range leaves stasis a few ticks later.
            Autotest.WaitFor(() => Live() is not null, 15, $"a live ship tagged {parts[0]}", () => Take(Live()!, new ID<Cosmoteer.Resources.ResourceRules>(parts[1])));
        };
        static void Take(Ship source, ID<Cosmoteer.Resources.ResourceRules> rid)
        {
            var sim = RequireSim();
            int taken = source.Resources.RemoveResources(rid, 100);
            if (taken == 0) throw new InvalidOperationException($"{source.Metadata.PlainShipName} holds no {rid}");
            int left = taken;
            foreach (var ship in Tech.Vaults.HumanShips(sim).OrderBy(sh => sh.UniqueID)) left -= ship.Resources.AddResources(rid, left, excludeConstructionSinks: true);
            if (left > 0) throw new InvalidOperationException($"no fleet storage for {left} {rid}");
            Autotest.Wait(1);
        }
        // Spec 2381: the recovering hand-over (the latest in the log): what a click on its line shows (the FocusStep value), and how many
        // recover markers show on ships and on loose crates.
        Autotest.Fields["ev_recover_focus"] = () =>
        {
            var (run, c) = Recovering();
            return (int)MissionFocus.Step(RequireRun().Game, run.RecoverWhere(c));
        };
        Autotest.Fields["ev_recover_named"] = () => Recovering().Run.SourceName is null ? 0 : 1;
        Autotest.Fields["ev_recover_ship_marks"] = () => RecoverMarks().Count(i => i.Node is Ship);
        Autotest.Fields["ev_recover_crate_marks"] = () => RecoverMarks().Count(i => i.Node is Cosmoteer.Resources.Nugget);
        Autotest.Fields["ev_recovering"] = () => Content.HandOverRun.Running(RequireRun()).Count(x => x.Run.Recovering(x.Context));
        // ev_spill <tag> <resource>: the live tagged ship breaks open: one unit leaves its storage and drifts as a crate beside it. Test only.
        Autotest.Commands["ev_spill"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var tag = new ID<SimObjectSpawner>(parts[0]);
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(parts[1]);
            Ship? Live() => RequireSim().Ships.Where(sh => sh.HasTag(tag)).OrderBy(sh => sh.UniqueID).FirstOrDefault();
            Autotest.WaitFor(() => Live() is not null, 15, $"a live ship tagged {parts[0]}", () =>
            {
                var ship = Live()!;
                if (ship.Resources.RemoveResources(rid, 1) != 1) throw new InvalidOperationException($"{ship.Metadata.PlainShipName} holds no {rid}");
                RequireSim().Nuggets.AddNugget(new Cosmoteer.Resources.Nugget(rid, 1, ship.WorldCenter + new Vector2(ship.WorldBoundingRadius + 50f, 0), Direction.Zero));
                Autotest.Wait(2);
            });
        };
        // ev_collect <resource>: every loose crate of the resource goes into the fleet, as crew carrying it home would. Test only.
        Autotest.Commands["ev_collect"] = arg =>
        {
            var sim = RequireSim();
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(arg.Trim());
            var crates = sim.Nuggets.Where(n => n.ResourceType == rid).ToList();
            if (crates.Count == 0) throw new InvalidOperationException($"no loose {rid}");
            foreach (var crate in crates)
            {
                int left = crate.Quantity;
                sim.Nuggets.RemoveNugget(crate);
                foreach (var ship in Tech.Vaults.HumanShips(sim).OrderBy(sh => sh.UniqueID)) left -= ship.Resources.AddResources(rid, left, excludeConstructionSinks: true);
                if (left > 0) throw new InvalidOperationException($"no fleet storage for {left} {rid}");
            }
            Autotest.Wait(2);
        };
        // Spec 2382: ev_carry_check <resource>: a crew member of the first human ship takes the one stored unit in hand. In the same tick (an
        // idle crew member puts a carried unit back within a second): the fleet still holds it, the event needs and the open hand-over's
        // hail line count it, and a cost takes it from the crew. Then the unit goes back to storage. Test only.
        Autotest.Commands["ev_carry_check"] = arg =>
        {
            var run = RequireRun();
            var sim = RequireSim();
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(arg.Trim());
            var ships = Tech.Vaults.HumanShips(sim).OrderBy(sh => sh.UniqueID).ToList();
            int held = FleetHold.Units(sim, rid);
            Autotest.Check(held == 1, $"the fleet holds one {rid} (actual {held})");
            var ship = ships.FirstOrDefault(sh => sh.Resources.RemoveResources(rid, 1) == 1) ?? throw new InvalidOperationException($"no stored {rid}");
            var soul = ship.Crew.Assigned.Where(c => c.CarriedResource.Quantity == 0).OrderBy(c => c.UniqueID).FirstOrDefault()
                ?? throw new InvalidOperationException("no crew member with free hands");
            soul.CarriedResource = new Cosmoteer.Crew.CarriedResource(1, rid);
            Autotest.Check(FleetHold.Carried(sim, rid) == 1 && FleetHold.Units(sim, rid) == 1, "a carried unit still counts as held");
            var snap = EventRunner.Snap(run, sim, 0, run.CurrentTier, EventRunner.CurrentTechValue(run));
            Autotest.Check(snap.Resources[rid.ToString()] == 1, "event needs count the carried unit");
            var h = OpenHandOvers().FirstOrDefault(o => o.Item == rid) ?? throw new InvalidOperationException($"no open hand-over of {rid}");
            var contact = h.Contact.TargetShip ?? throw new InvalidOperationException("the hand-over contact is not live");
            Autotest.Check(EventHail.Lines(run, sim, ships[0], contact).Any(e => e.ID == h.Page), "the hand-over line shows with the unit carried");
            Autotest.Check(FleetHold.Take(sim, rid, 1) == 1 && FleetHold.Units(sim, rid) == 0, "a cost takes the carried unit");
            if (ship.Resources.AddResources(rid, 1, excludeConstructionSinks: true) != 1) throw new InvalidOperationException($"no storage to put {rid} back");
        };
        // 1 while an open hand-over's line cannot show and its objective line says why (spec 2382).
        Autotest.Fields["ev_handover_block"] = () => Content.HandOverRun.Running(RequireRun()).Any(x => x.Run.Block(x.Context) is not null)
            || OpenGoods().Any(g => g.Held && HandOvers.LineBlock(RequireRun(), RequireSim(), g.Contact) is not null) ? 1 : 0;
        // ev_storage_fill <resource>: fills every human ship's storage with the resource. ev_storage_clear <resource>: takes all of it out. Test only.
        Autotest.Commands["ev_storage_fill"] = arg =>
        {
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(arg.Trim());
            foreach (var ship in Tech.Vaults.HumanShips(RequireSim()))
                while (ship.Resources.AddResources(rid, 100, excludeConstructionSinks: true) > 0) { }
            Autotest.Wait(1);
        };
        Autotest.Commands["ev_storage_clear"] = arg =>
        {
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(arg.Trim());
            foreach (var ship in Tech.Vaults.HumanShips(RequireSim()))
                while (ship.Resources.RemoveResources(rid, 100) > 0) { }
            Autotest.Wait(1);
        };
        // ev_storage_room <slots>: every human ship gets at least this many empty cargo tiles that take any item. It empties tiles of
        // vanilla cargo (not tech, not Hot Cargo items), fullest first, in ship and tile order. Sim state: use "mp" in co-op.
        Autotest.Commands["ev_storage_room"] = arg =>
        {
            int want = Int(arg.Trim());
            foreach (var ship in Tech.Vaults.HumanShips(RequireSim()).OrderBy(s => s.UniqueID))
            {
                var tiles = Cosmoteer.Ships.Parts.Resources.FlexResourceGrid.GetAllOnShip(ship).SelectMany(g => g)
                    .Where(t => t.PreferredResourceType.Confirmed is null).ToList();
                int free = tiles.Count(t => !t.HasResources);
                foreach (var t in tiles.Where(t => t.HasResources && !t.ResourceType!.Value.ToString().StartsWith("yarden_zamir.", StringComparison.Ordinal))
                    .OrderByDescending(t => t.Resources).ToList())
                {
                    if (free >= want) break;
                    t.ClearResources();
                    free++;
                }
                if (free < want) throw new InvalidOperationException($"{ship.Metadata.PlainShipName}: only {free} of {want} cargo tiles can be free");
            }
            Autotest.Wait(1);
        };
        // Item actions (spec 1111 to 1118). Test only.
        // item_give <resource>: one unit into the acting player's first ship with room.
        Autotest.Commands["item_give"] = arg =>
        {
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(arg.Trim());
            var sim = RequireSim();
            var ship = PlayerShips(sim).FirstOrDefault(s => s.Resources.AddResources(rid, 1, excludeConstructionSinks: true) == 1)
                ?? throw new InvalidOperationException($"no ship of player {ActingPlayer()} has room for {rid}");
            Log.Info($"AUTOTEST {rid} into {ship.Metadata.PlainShipName}");
        };
        // item_action <resource> <action>: the acting player uses the action on its first storage part that holds the resource (MP input).
        Autotest.Commands["item_action"] = arg =>
        {
            var p = arg.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (p.Length != 2) throw new InvalidOperationException("usage: item_action <resource> <action>");
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(p[0]);
            var part = ItemPart(RequireSim(), rid) ?? throw new InvalidOperationException($"no storage part of player {ActingPlayer()} holds {rid}");
            RequireRun().Game.NetManager.EnqueueInput(new ItemActionInput(part, rid, p[1]));
            Autotest.Wait(1);
        };
        // item_select <resource>: selects the local player's storage part that holds the resource, or clears the selection ("none").
        // The field item_button is 1 while the item's action button shows for that selection.
        Autotest.Commands["item_select"] = arg =>
        {
            var sim = RequireSim();
            if (arg.Trim() == "none") { sim.PlayerInput.ClearSelectedParts(); return; }
            var rid = new ID<Cosmoteer.Resources.ResourceRules>(arg.Trim());
            _selectedItem = rid;
            sim.PlayerInput.SelectSinglePart(ItemPart(sim, rid) ?? PlayerShips(sim).SelectMany(s => s.Parts).OrderBy(x => x.Location.X).ThenBy(x => x.Location.Y)
                .First(x => Cosmoteer.Ships.Parts.Resources.FlexResourceGrid.GetAllOnPart(x).Any()));
        };
        Autotest.Fields["item_button"] = () =>
            _selectedItem is { } r && ItemActionButton.Target(RequireRun().Game, r.GetResourceRules()) is not null ? 1 : 0;
        // Patrol listen (spec 1122, 1123). Test only.
        // ev_sensor_build: builds a vanilla sensor array next to the acting player's first ship. ev_sensor_works: 1 while one can listen.
        Autotest.Commands["ev_sensor_build"] = _ =>
        {
            var ship = PlayerShips(RequireSim()).FirstOrDefault() ?? throw new InvalidOperationException($"player {ActingPlayer()} has no ship");
            RequireRun().Mode.Techs.UnlockTech(new ID<Cosmoteer.Modes.Career.TechTree.TechRules>(PatrolListen.SensorArrayId.ToString()));
            var at = StartingVault.PlaceOutside(ship, ship.Rules.PartsByID[PatrolListen.SensorArrayId], requireCrewPath: false);
            Log.Info($"AUTOTEST sensor array on {ship.Metadata.PlainShipName} at {at}");
        };
        Autotest.Fields["ev_sensor_works"] = () => SensorArray(RequireSim()) is { } p && PatrolListen.Works(p) ? 1 : 0;
        // ev_sensor_select: selects the local player's sensor array, as a click does. ev_listen_button: 1 while its listen button can start.
        Autotest.Commands["ev_sensor_select"] = _ => RequireSim().PlayerInput.SelectSinglePart(SensorArray(RequireSim()) ?? throw new InvalidOperationException("no sensor array"));
        Autotest.Fields["ev_listen_button"] = () =>
            PatrolListenButton.Selected(RequireRun().Game) is { } p && PatrolListenButton.Unmet(RequireRun(), p) is null ? 1 : 0;
        // ev_sensor_camera: test only. The camera stops following ships and shows the ship with the sensor array (screenshots).
        Autotest.Commands["ev_sensor_camera"] = _ =>
        {
            var ship = SensorArray(RequireSim())?.Ship ?? throw new InvalidOperationException("no sensor array");
            var view = RequireSim().Camera.ViewController;
            view.ClearFocus(clearFramesOfReferenceAndRotation: true);
            view.FRLocation = ship.WorldCenter;
            float size = Math.Max(120f, ship.WorldBoundingRadius * 3f);
            view.ZoomToFit(new Vector2(size, size), instant: true);
        };
        // ev_listen: the acting player's sensor array starts a listen (the real MP input).
        Autotest.Commands["ev_listen"] = _ =>
        {
            var sensor = SensorArray(RequireSim()) ?? throw new InvalidOperationException($"player {ActingPlayer()} has no sensor array");
            RequireRun().Game.NetManager.EnqueueInput(new PatrolListenInput(sensor));
            Autotest.Wait(1);
        };
        // ev_listen_force 1|0: the next listen succeeds or fails. ev_listen_forget: the heard faction ships can be heard again.
        Autotest.Commands["ev_listen_force"] = arg => RequireRun().Test.PatrolListenForced = arg.Trim() == "1";
        Autotest.Commands["ev_listen_forget"] = _ => RequireRun().State.Events.Listened.Clear();
        Autotest.Fields["ev_listening"] = () => RequireRun().State.Events.Listen is null ? 0 : 1;
        Autotest.Fields["ev_listen_progress"] = () => PatrolListen.Progress(RequireRun()) ?? -1;
        Autotest.Fields["ev_listened"] = () => RequireRun().State.Events.Listened.Count;
        // 1 while the acting player's first ship has a faction ship to listen to.
        Autotest.Fields["ev_listen_target"] = () =>
            PlayerShips(RequireSim()).FirstOrDefault() is { } s && PatrolListen.TargetFor(RequireRun(), RequireSim(), s) is not null ? 1 : 0;
        // 1 when the nearest faction ship was heard, and the listen target (if any) is another ship.
        Autotest.Fields["ev_faction_heard"] = () =>
        {
            var nearest = CommsTarget("faction");
            var target = PlayerShips(RequireSim()).FirstOrDefault() is { } s ? PatrolListen.TargetFor(RequireRun(), RequireSim(), s) : null;
            return RequireRun().State.Events.Listened.Contains(nearest.UniqueID) && target != nearest ? 1 : 0;
        };
        // ev_faction_goto <distance>: puts the player ships this far from the hull of the nearest faction ship.
        Autotest.Commands["ev_faction_goto"] = arg =>
        {
            var ship = CommsTarget("faction");
            MoveNextTo(RequireSim(), ship.WorldCenter, ship.WorldBoundingRadius + float.Parse(arg, CultureInfo.InvariantCulture));
        };
        // Rescue Beacon (spec 2351, 2352). Test only.
        // ev_money_zero: the acting player's money goes to 0. ev_rescue_tip: 1 when the fire action's tooltip lines show the fee.
        Autotest.Commands["ev_money_zero"] = _ =>
        {
            var state = RequireRun().Game.GetPlayerState(ActingPlayer(), deterministic: true);
            state.AddMoney(-state.Money);
        };
        Autotest.Fields["ev_rescue_tip"] = () =>
        {
            var run = RequireRun();
            var part = ItemPart(RequireSim(), new ID<Cosmoteer.Resources.ResourceRules>("yarden_zamir.rescue_beacon")) ?? throw new InvalidOperationException("no rescue beacon aboard");
            string tip = ItemActions.Handlers["rescue"].ToolTip(run, part) ?? "";
            Log.Info($"AUTOTEST rescue tip: {tip}");
            return tip.Contains(RescueBeacon.Fee(run).ToString("N0"), StringComparison.Ordinal) ? 1 : 0;
        };
        // The nearest trade station's beacon stock, and its shop price as a share of Events.RescueBeaconPrice money units (1 or more: only
        // the heat markup comes on top).
        // ev_stop: the player ships drop their orders (vanilla CommandManager.Clear), for example a move order from pt_goto.
        Autotest.Commands["ev_stop"] = _ => { foreach (var s in RequireSim().Ships.HumanPlayerSignificantShips.ToList()) s.Commands.Clear(); };
        Autotest.Fields["ev_station_beacons"] = () => NearestStation()?.Resources.GetResourceTotal(RescueBeacon.Id, includeStored: true, includeCarried: false) ?? -1;
        Autotest.Fields["ev_rescue_price_ratio"] = () =>
        {
            var run = RequireRun();
            var station = NearestStation() ?? throw new InvalidOperationException("no live trade station");
            return RequireSim().Mode.GetResourceBuyCost(RescueBeacon.Id, station.Metadata.PlayerIndex) / (double)RescueBeacon.Price(run);
        };
        Autotest.Fields["ev_rescues"] = () => RequireRun().State.Events.Rescues.Count(r => r.LeaveAt < 0);
        Autotest.Fields["ev_rescue_pulling"] = () => RequireRun().State.Events.Rescues.Any(r => r.Pulling && r.LeaveAt < 0) ? 1 : 0;
        Autotest.Fields["ev_rescue_arrivals"] = () => RescueBeacon.Arrivals;
        // The first running rescue: the tug's speed.
        Autotest.Fields["ev_tug_speed"] = () => RequireRun().State.Events.Rescues.FirstOrDefault(x => x.LeaveAt < 0) is { } r && RequireSim().Ships[r.Tug] is { } tug
            ? tug.Physics.Body.LinearVelocity.Length() : -1;
        // ev_rescue_camera: test only. The camera stops following ships and frames the tug and the towed ship (screenshots).
        Autotest.Commands["ev_rescue_camera"] = _ =>
        {
            var sim = RequireSim();
            var r = RequireRun().State.Events.Rescues.FirstOrDefault(x => x.LeaveAt < 0) ?? throw new InvalidOperationException("no running rescue");
            var tug = sim.Ships[r.Tug] ?? throw new InvalidOperationException("the tug is not live");
            var towed = sim.Ships[r.Towed] ?? throw new InvalidOperationException("the towed ship is not live");
            var view = sim.Camera.ViewController;
            view.ClearFocus(clearFramesOfReferenceAndRotation: true);
            view.FRLocation = (tug.WorldCenter + towed.WorldCenter) / 2f;
            float size = tug.WorldCenter.DistanceTo(towed.WorldCenter) + tug.WorldBoundingRadius + towed.WorldBoundingRadius + 100f;
            view.ZoomToFit(new Vector2(size, size), instant: true);
        };
        // ev_tug_kill: removes the tug of the first running rescue, as if it was destroyed.
        Autotest.Commands["ev_tug_kill"] = _ =>
        {
            var sim = RequireSim();
            var r = RequireRun().State.Events.Rescues.FirstOrDefault(x => x.LeaveAt < 0) ?? throw new InvalidOperationException("no running rescue");
            sim.Ships.Remove(sim.Ships[r.Tug] ?? throw new InvalidOperationException("the tug is not live"), dispose: true, handleLostShip: false);
            Autotest.Wait(1);
        };
        // item_force <n>: the next item action picks content n (1-based). ev_force_outcome <n>: the next event roll picks outcome n.
        Autotest.Commands["item_force"] = arg => RequireRun().Test.ItemForcedContent = int.Parse(arg.Trim()) - 1;
        Autotest.Commands["ev_force_outcome"] = arg => RequireRun().Test.EventForcedOutcome = int.Parse(arg.Trim()) - 1;
        // ev_contact_mark remembers the courier contact. ev_contact_hostile: 1 while it is live and an enemy of the players.
        // ev_contact_gone: 1 once it left the system.
        Autotest.Commands["ev_contact_mark"] = _ => _markedContact = CourierContact(RequireSim()).Id;
        Autotest.Fields["ev_contact_hostile"] = () =>
        {
            var sim = RequireSim();
            var id = _markedContact ?? throw new InvalidOperationException("ev_contact_mark first");
            return sim.Ships[id] is { } c && SimQueries.FirstHumanShip(sim) is { } h && c.IsEnemiesWith(h) ? 1 : 0;
        };
        Autotest.Fields["ev_contact_gone"] = () =>
        {
            var sim = RequireSim();
            var id = _markedContact ?? throw new InvalidOperationException("ev_contact_mark first");
            return sim.Ships[id] is null && !sim.Stasis.Any(st => st.ReservedObjectID == id) ? 1 : 0;
        };
        Autotest.Commands["ev_courier_goto"] = _ =>
        {
            var sim = RequireSim();
            var contact = CourierContact(sim);
            Log.Info($"AUTOTEST courier contact {contact.Id} live={contact.Live is not null} at {contact.Location}");
            // Ship sight is short (a small control room sees 400), and a cloudy nebula cuts it to 30 % (about 120). The contact can spawn
            // in one, so the ships stop 40 outside its hull: then it is in sight in every nebula.
            float offset = (contact.Live?.WorldBoundingRadius ?? 300f) + 40f;
            foreach (var s in sim.Ships.HumanPlayerSignificantShips.ToList())
            {
                Autotest.Teleport(s, contact.Location + new Halfling.Geometry.Vector2(offset + s.WorldBoundingRadius, 0));
                offset += 2 * s.WorldBoundingRadius + 100f;
            }
            Autotest.Wait(3);
        };
        Autotest.Fields["ev_courier_seen"] = () =>
        {
            var run = RequireRun();
            if (CourierContact(RequireSim()).Live is not { } ship) return -1;
            int team = run.Game.GetPlayerState(run.Game.LocalPlayerIndex, deterministic: true).Team; // determinism: autotest field reads local player team sight
            return ship.IsWithinSightOfTeam(team) ? 1 : 0;
        };
        // Reputation with the faction that controls the system, for the Reputation outcome effect.
        Autotest.Fields["ev_rep"] = () =>
        {
            var faction = RequireSim().MapNode?.ControllingFaction ?? throw new InvalidOperationException("no faction controls this system");
            return RequireRun().Mode.GetFactionReputation(faction);
        };
        Autotest.Commands["ev_rep_mark"] = _ => { double at = Autotest.Fields["ev_rep"](); Autotest.Fields["ev_rep_gain"] = () => Autotest.Fields["ev_rep"]() - at; };
        // ev_spawn <content spawn ID>: runs the spawn around the fleet, like a Spawn outcome. Test only.
        Autotest.Commands["ev_spawn"] = arg =>
        {
            var sim = RequireSim();
            var at = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships");
            EventLibrary.Spawn(arg).Generate(sim, new Halfling.Random.FastRand(4321UL), loadInstantly: true, rootLoc: at, addExistingSpawnTags: true);
            Autotest.Wait(2);
        };
        // Wanted (spec 470-472): vanilla wanted status in this system, and the saved warning state.
        Autotest.Fields["ev_wanted"] = () => ((CareerSimModeManager)RequireSim().Mode).Wanted.IsLocalPlayerWanted ? 1 : 0;
        Autotest.Fields["ev_wanted_warned"] = () => RequireRun().State.Events.WantedWarned ? 1 : 0;
        // Relic ship (spec 765).
        Autotest.Fields["ev_relic_sector"] = () => RequireRun().State.Events.RelicSector;
        Autotest.Fields["ev_relic_dist"] = () =>
        {
            var sim = RequireSim();
            var found = Abandoned.RelicLocations(sim);
            if (found.Count == 0) return -2;
            return sim.Ships.HumanPlayerSignificantShips.Min(h => h.DetWorldCenter.DistanceTo(found[0].Location) - h.WorldBoundingRadius) - found[0].Radius;
        };
        Autotest.Fields["ev_relic_messaged"] = () => RequireRun().State.Events.RelicMessaged ? 1 : 0;
        Autotest.Commands["ev_relic_spawn"] = _ => { Abandoned.SpawnRelic(RequireRun(), RequireSim()); Autotest.Wait(2); };
        // ev_relic_goto <distance>: puts the player ships this far from the relic's hull (two calls: the first loads it out of stasis).
        Autotest.Commands["ev_relic_goto"] = arg =>
        {
            var sim = RequireSim();
            var found = Abandoned.RelicLocations(sim);
            if (found.Count == 0) throw new InvalidOperationException("no relic ship in this system");
            MoveNextTo(sim, found[0].Location, found[0].Radius + float.Parse(arg, CultureInfo.InvariantCulture));
        };
        // ev_hulk_track: the live abandoned ship that came after the last ev_signal (a signal wreck, spec 2353) becomes the test hulk of the
        // ev_hulk_ commands and fields. Object IDs are random, so "newest" means "not there at ev_signal".
        Autotest.Commands["ev_hulk_track"] = _ =>
        {
            var sim = RequireSim();
            var fresh = sim.Ships.Where(s => s.HasLabel(Abandoned.Label) && !s.HasTag(Abandoned.RelicTag) && !_abandonedAtSignal.Contains(s.UniqueID)).ToList();
            if (fresh.Count != 1)
            {
                // Signal wrecks that Hulks.Check has not seen live yet: where they are now, so a failure names the cause.
                var players = sim.Ships.HumanPlayerSignificantShips.ToList();
                var pending = RequireRun().State.Events.SignalWrecks.Keys.Select(wreck => sim.Ships[wreck] is { } w
                    ? $"{wreck} live, abandoned label {w.HasLabel(Abandoned.Label)}, {w.Parts.Count} parts, heat depth {Worlds.HeatZone.Depth(sim, w.DetWorldCenter):0.00}, " +
                      $"nearest player {(players.Count > 0 ? players.Min(p => p.DetWorldCenter.DistanceTo(w.DetWorldCenter)) : -1):0}"
                    : $"{wreck} not live (stasis or gone)");
                throw new InvalidOperationException($"{fresh.Count} live abandoned ships came after the last ev_signal, not 1; signal wrecks not seen live: [{string.Join("; ", pending)}]; " +
                    $"live range {sim.Rules.StasisLiveRange:0}");
            }
            _hulk = fresh[0].UniqueID;
            AddHulkFields();
        };
        // ev_abandoned: spawns a vanilla abandoned ship (the sector generator's own spawner) 1,500 from the fleet and marks it as the
        // test hulk. ev_abandoned_goto [distance]: puts the player ships this far from its hull (default 150).
        Autotest.Commands["ev_abandoned"] = _ => SpawnVanillaAbandoned();
        Autotest.Commands["ev_abandoned_goto"] = arg =>
        {
            var wreck = TestHulk();
            MoveNextTo(RequireSim(), wreck.WorldCenter, wreck.WorldBoundingRadius + (arg.Trim().Length > 0 ? float.Parse(arg, CultureInfo.InvariantCulture) : 150f));
        };
        // Spec 1107, 2354 (Hulks.EnsureHold). ev_hold_bare <resource>: spawns a junk wreck (20 % to 50 % health) of the first vanilla combat
        // design, by ID, with no storage part, 1,500 from the fleet, marks it as the test hulk, and makes it hold the resource.
        // ev_hold_heal: the health that the build added to the other parts (0: the wreck stays a wreck). ev_hold_bays: its storage parts.
        // ev_hold_stasis: the test hulk goes into stasis like a ship that leaves the live area, then the fleet goes back and it loads again.
        Autotest.Commands["ev_hold_bare"] = arg => SpawnBareWreck(new ID<Cosmoteer.Resources.ResourceRules>(arg.Trim()));
        Autotest.Fields["ev_hold_heal"] = () => _holdHeal;
        Autotest.Fields["ev_hold_bays"] = () => TestHulk().Parts.Count(p => p.Rules.Components.OfType<Cosmoteer.Ships.Parts.Resources.FlexResourceGridRules>().Any());
        Autotest.Commands["ev_hold_stasis"] = _ =>
        {
            var sim = RequireSim();
            var hulk = TestHulk();
            Vector2 at = hulk.DetWorldCenter;
            Autotest.Teleport(hulk, at + new Vector2(sim.Rules.StasisLiveRange * 4f, 0f));
            if (hulk.OnEnteringStasis()) throw new InvalidOperationException($"{hulk.Metadata.PlainShipName} has no stasis spawner of its own");
            Log.Info($"AUTOTEST hold wreck {hulk.UniqueID} in stasis: {sim.Ships[hulk.UniqueID] is null}");
            MoveNextTo(sim, at + new Vector2(sim.Rules.StasisLiveRange * 4f, 0f), 600f);
            Autotest.WaitFor(() => sim.Ships[hulk.UniqueID] is not null, 15, "the wreck back from stasis", () => { });
        };
        // Hulk loot (spec 1124 to 1126). ev_hulk_force <kind> <loot number>: the next hulk gets this loot (all machines in co-op: mp).
        Autotest.Commands["ev_hulk_force"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 2) throw new InvalidOperationException("usage: ev_hulk_force <kind> <loot number>");
            RequireRun().Test.HulkForced = (Hulks.Kind(p[0]).ID, Int(p[1]) - 1);
        };
        // ev_hulk_wreck shoot|salvage: destroys the hold of the test hulk (the parts with its loot), by weapons (vanilla destroyed drop rates) or by
        // salvage (salvage drop rates: a Tracer Beacon drops only then).
        Autotest.Commands["ev_hulk_wreck"] = arg =>
        {
            bool salvage = arg.Trim() switch { "shoot" => false, "salvage" => true, _ => throw new InvalidOperationException("ev_hulk_wreck needs: shoot|salvage") };
            var hulk = TestHulk();
            // Vanilla hits (Part.OnHit), like a weapon or a salvage beam, until the part is gone. Resistances can shrink a hit, so it repeats.
            var hold = RequireRun().State.Events.Hulks.TryGetValue(hulk.UniqueID, out var h) ? h.Hold : throw new InvalidOperationException("the test hulk has no loot");
            foreach (var part in hold.Select(x => hulk.Parts[x.Cell]).OfType<Cosmoteer.Ships.Parts.Part>().ToList())
                for (int i = 0; i < 20 && !part.IsDestroyed; i++)
                    part.OnHit(part.Rules.MaxHealth, salvage ? Cosmoteer.DamageType.Salvage : null);
            Log.Info($"AUTOTEST hulk wreck {arg.Trim()}: hold {string.Join(", ", hold.Select(c => hulk.Parts[c.Cell] is { } x ? $"{x.Rules.ID}@{x.Location} health {x.Health}" : $"{c.Cell} gone"))}");
            Autotest.Wait(1);
        };
        // ev_hulk_camera: test only. The camera stops following ships and shows the test hulk (screenshots).
        Autotest.Commands["ev_hulk_camera"] = _ =>
        {
            var hulk = TestHulk();
            var view = RequireSim().Camera.ViewController;
            view.ClearFocus(clearFramesOfReferenceAndRotation: true);
            view.FRLocation = hulk.WorldCenter;
            float size = Math.Max(60f, hulk.WorldBoundingRadius * 2.5f);
            view.ZoomToFit(new Vector2(size, size), instant: true);
        };
        // ev_hulk_stocked: 1 while the test hulk has loot whose hold did not break open. ev_hulk_messaged: 1 once its approach message showed.
        Autotest.Fields["ev_hulk_stocked"] = () => _hulk is { } id && RequireRun().State.Events.Hulks.ContainsKey(id) ? 1 : 0;
        Autotest.Fields["ev_hulk_messaged"] = () => _hulk is { } id && RequireRun().State.Events.Hulks.TryGetValue(id, out var h) && h.Messaged ? 1 : 0;
        // ev_hulk_<resource>: units of it in the test hulk's storage and tanks. SpawnVanillaAbandoned adds these fields, because rules load after Register.
        // Comms (spec 767-771). ev_comms <target> <button text>: clicks the comms button whose plain text contains the text.
        Autotest.Commands["ev_comms"] = arg =>
        {
            int space = arg.IndexOf(' ');
            if (space < 0) throw new InvalidOperationException("ev_comms needs: target text");
            string which = arg[..space], text = arg[(space + 1)..];
            var page = CommsPage(which) ?? throw new InvalidOperationException($"the {which} ship shows no Hot Cargo comms page");
            var button = page.Buttons.FirstOrDefault(b => EventView.Plain(b.Text).Contains(text, StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"no comms button with '{text}' on the {which} ship; buttons: {string.Join(" | ", page.Buttons.Select(b => EventView.Plain(b.Text)))}");
            if (!button.SelfInputActive) throw new InvalidOperationException($"comms button '{text}' is disabled");
            // A shared choice gets its click from the comms tab's shared choice panel; headless, send what the panel sends (first pick).
            if (button is Ui.HailChoice choice && page.Shared is { } shared)
                RequireRun().Game.NetManager.EnqueueInput(new SharedChoice.SharedChoiceInput(shared.Domain, shared.Serial, SharedChoice.SharedChoiceAction.Choose, choice.Option));
            else button.OnClick?.Invoke(null, EventArgs.Empty);
            Autotest.Wait(2);
        };
        // ev_open <target>: opens the real comms window to the target. ev_click <target> <text>: runs one frame of its dialogue tab,
        // then clicks the tab button whose plain text contains the text, like a player (spec 769: the tab wires shared choices).
        Autotest.Commands["ev_open"] = arg =>
        {
            var game = RequireRun().Game;
            var caller = SimQueries.FirstHumanShip(RequireSim()) ?? throw new InvalidOperationException("no player ship");
            game.Gui.FloatingWindows.AddChild(new Cosmoteer.Modes.Career.Comms.CommWindow(game, caller, CommsTarget(arg.Trim())));
            Autotest.Wait(1);
        };
        // ev_dialogue <target>: the open comms window with the target shows its dialogue tab (a station opens on its missions tab).
        Autotest.Commands["ev_dialogue"] = arg =>
        {
            var callee = CommsTarget(arg.Trim());
            if (!Cosmoteer.Modes.Career.Comms.CommWindow.s_openWindows.TryGetValue(callee, out var window)) throw new InvalidOperationException($"no comms window with the {arg.Trim()} ship (ev_open first)");
            window._tabs.TabsListBox.SelectedWidget = window._dialogueTab ?? throw new InvalidOperationException($"the {arg.Trim()} ship offers no dialogue");
            Autotest.Wait(1);
        };
        Autotest.Commands["ev_click"] = arg =>
        {
            int space = arg.IndexOf(' ');
            if (space < 0) throw new InvalidOperationException("ev_click needs: target text");
            string which = arg[..space], text = arg[(space + 1)..];
            var tab = Ui.CommsHail.OpenTab(CommsTarget(which)) ?? throw new InvalidOperationException($"no open comms tab with the {which} ship (ev_open first)");
            tab.OnUpdatingUIState(null, EventArgs.Empty);
            var buttons = tab._currentDialogue?.Buttons ?? throw new InvalidOperationException($"the {which} comms tab shows no page");
            int index = buttons.FindIndex(b => EventView.Plain(b.Text).Contains(text, StringComparison.Ordinal));
            if (index < 0) throw new InvalidOperationException($"no comms button with '{text}' on the {which} tab; buttons: {string.Join(" | ", buttons.Select(b => EventView.Plain(b.Text)))}");
            if (!tab._dialogueButtonsBox.Children[index].SelfInputActive) throw new InvalidOperationException($"comms button '{text}' is disabled");
            tab.ButtonPressed(index);
            Autotest.Wait(2);
        };
        // expectcomms <target> <text> 1|0: the target's Hot Cargo comms page has (1) or lacks (0) a button or line with the text.
        Autotest.Commands["expectcomms"] = arg =>
        {
            var parts = arg.Split(' ');
            string which = parts[0], want = parts[^1], text = string.Join(' ', parts[1..^1]);
            var page = CommsPage(which);
            string all = page is null ? "" : EventView.Plain(page.PrimaryDialogue) + "\n" + string.Join("\n", page.Buttons.Select(b => EventView.Plain(b.Text)));
            bool has = all.Contains(text, StringComparison.Ordinal);
            Autotest.Check(has == (want == "1"), $"{which} comms {(want == "1" ? "show" : "do not show")} '{text}'");
        };
        Autotest.Fields["ev_carrier"] = () => RequireRun().State.Events.Pending?.Carrier is null ? 0 : 1;
        // 1 when the pending page's carrier is hailing the local player (vanilla hailer list).
        Autotest.Fields["ev_hailing"] = () =>
        {
            var run = RequireRun();
            if (run.State.Events.Pending?.Carrier is not { } id) return 0;
            var mode = (CareerSimModeManager)RequireSim().Mode;
            return mode.ShipsHailingPlayer.TryGetValue(run.Game.LocalPlayerIndex, out var list) && list.Any(h => h.Item1.UniqueID == id) ? 1 : 0; // determinism: autotest field reads local player open hails
        };
        // ev_carrier_goto: the player ships go to clear spots next to the carrier (Autotest.ClearSpotNear: no ship and no sun heat zone).
        Autotest.Commands["ev_carrier_goto"] = _ =>
        {
            var sim = RequireSim();
            // A carrier far from the players is in stasis. The first call then only brings the players close, and the carrier comes back live.
            var asleep = RequireRun().State.Events.Pending?.Carrier is { } id && sim.Ships[id] is null ? sim.Stasis[id] : null;
            var carrier = asleep is null ? CommsTarget("carrier") : null;
            var center = asleep?.Location ?? carrier!.DetWorldCenter;
            float radius = carrier?.WorldBoundingRadius ?? 800f;
            float offset = radius + 100f;
            foreach (var s in sim.Ships.HumanPlayerSignificantShips.ToList())
            {
                Autotest.Teleport(s, Autotest.ClearSpotNear(sim, center, offset + s.WorldBoundingRadius, s.WorldBoundingRadius));
                offset += 2 * s.WorldBoundingRadius + 100f;
            }
            Autotest.Wait(2);
        };
        Autotest.Commands["ev_kill_carrier"] = _ =>
        {
            var ship = CommsTarget("carrier");
            RequireSim().Ships.Remove(ship, dispose: true, handleLostShip: false);
            Autotest.Wait(2);
        };
        Autotest.Fields["ev_pending"] = () => RequireRun().State.Events.Pending is null ? 0 : 1;
        // Spec 476: the choices of the waiting page that the local player can pick now, as the page shows them.
        Autotest.Fields["ev_open_choices"] = () => RequireRun().State.Events.Pending is { } p
            ? EventView.Pending(RequireRun(), RequireSim(), p, RequireRun().Game.LocalPlayerIndex).Choices.Count(c => c.Enabled) // determinism: test field, reads the local view only
            : throw new InvalidOperationException("no page waits");
        Autotest.Fields["ev_seen"] = () => RequireRun().State.Events.Seen.Values.Sum();
        Autotest.Fields["ev_result"] = () => RequireRun().State.Events.LastResult?.Serial ?? 0;
        // Spec 2230: recent paid heat cuts, and 1 while the paid heat cuts are on offer.
        Autotest.Fields["ev_heat_buys"] = () => RequireRun().State.HeatBuys;
        Autotest.Fields["ev_heat_buy_open"] = () => RequireRun().HeatBuyOpen() ? 1 : 0;
        // expectresultline <0|1> <text>: whether an effect line of the last result holds the text (plain, without XML).
        Autotest.Commands["expectresultline"] = arg =>
        {
            var parts = arg.Split(' ', 2, StringSplitOptions.TrimEntries);
            var lines = RequireRun().State.Events.LastResult?.Lines ?? throw new InvalidOperationException("no event result");
            bool has = lines.Any(l => EventView.Plain(l).Contains(parts[1], StringComparison.Ordinal));
            Autotest.Check(has == (parts[0] == "1"), $"result lines {(parts[0] == "1" ? "hold" : "do not hold")} '{parts[1]}': {string.Join(" | ", lines.Select(EventView.Plain))}");
        };
        // 1 when the page that was pending at the last ev_mark has a result.
        Autotest.Fields["ev_answered"] = () => MarkedSerial > 0 && RequireRun().State.Events.LastResult?.Serial >= MarkedSerial ? 1 : 0;
        Autotest.Fields["ev_signals"] = () => RequireSim().Doodads.Count(d => d.Tags?.Contains(EventRunner.SignalTag) == true);
        Autotest.Fields["ev_stdmoney"] = () => EventRunner.Credits(RequireRun(), 1f, 0f, RequireRun().CurrentTier, 0);
    }


    static void MoveNextTo(SimRoot sim, Vector2 center, float offset)
    {
        foreach (var s in sim.Ships.HumanPlayerSignificantShips.ToList())
        {
            Autotest.Teleport(s, center + new Vector2(offset + s.WorldBoundingRadius, 0));
            offset += 2 * s.WorldBoundingRadius + 100f;
        }
        Autotest.Wait(2);
    }

    /// <summary>The abandoned ship that ev_abandoned spawned last.</summary>
    static Cosmoteer.Game.ObjectID? _hulk; // static-state: autotest target hulk handle
    // ev_signal records its signal POI and the abandoned ships that existed before it, for ev_signal_goto and ev_hulk_track.
    static Cosmoteer.Game.ObjectID? _signal; // static-state: autotest target signal handle
    static HashSet<Cosmoteer.Game.ObjectID> _abandonedAtSignal = []; // static-state: autotest abandoned ship snapshot
    static int _hulkSpawns, _opened = -1; // static-state: autotest target hulk handle

    static Ship TestHulk() =>
        (_hulk is { } id ? RequireSim().Ships[id] : null) ?? throw new InvalidOperationException("no live test hulk (ev_abandoned first)");

    /// <summary>The live trade station nearest to the first player ship, or null.</summary>
    static Ship? NearestStation()
    {
        var sim = RequireSim();
        var me = SimQueries.FirstHumanShip(sim) ?? throw new InvalidOperationException("no player ship");
        return sim.Ships.Where(s => EventHail.TargetOf(s, me) == HailTarget.Station).MinBy(s => s.DetWorldCenter.DistanceSquaredTo(me.DetWorldCenter));
    }

    static void SpawnVanillaAbandoned()
    {
        var sim = RequireSim();
        var mode = (CareerSimModeManager)sim.Mode;
        var spawner = All(mode.SectorType.SystemGenerator.Spawners).OfType<ShipSpawner>().FirstOrDefault(s => s.Labels?.Contains(Abandoned.Label) == true)
            ?? throw new InvalidOperationException("no vanilla abandoned-ship spawner in the sector generator");
        var at = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships");
        var old = sim.Ships.Where(s => s.HasLabel(Abandoned.Label)).Select(s => s.UniqueID).ToHashSet();
        // Test distance, restored after, like SpawnSignal.
        var saved = spawner.Distance;
        try
        {
            spawner.Distance = new Halfling.Range<float>(1500f, 1500f);
            new SimulationGenerator { Spawners = [spawner] }.Generate(sim, new Halfling.Random.FastRand(99UL + (ulong)++_hulkSpawns), loadInstantly: true, rootLoc: at);
        }
        finally { spawner.Distance = saved; }
        _hulk = sim.Ships.Where(s => s.HasLabel(Abandoned.Label) && !s.HasTag(Abandoned.RelicTag) && !old.Contains(s.UniqueID)).MaxBy(s => s.UniqueID)?.UniqueID
            ?? throw new InvalidOperationException($"the abandoned-ship spawner made no live ship (in stasis: {sim.Stasis.Count(st => !old.Contains(st.ReservedObjectID))})");
        // Vanilla picks the spot with the sim random stream, so any change to that stream (more nuggets, #209) moved it, once into a
        // sun's heat zone where the hold burned. A clear spot (no ship, no heat zone) depends only on the sim state.
        var hulk = TestHulk();
        Autotest.Teleport(hulk, Autotest.ClearSpotNear(sim, at, 1500f, hulk.WorldBoundingRadius));
        AddHulkFields();
        Log.Info($"AUTOTEST vanilla abandoned ship {_hulk} spawned; abandoned ships: {sim.Ships.Count(s => s.HasLabel(Abandoned.Label))}");
        Autotest.Wait(2);
    }

    static float _holdHeal; // static-state: autotest diagnostic counter

    static void SpawnBareWreck(ID<Cosmoteer.Resources.ResourceRules> item)
    {
        var sim = RequireSim();
        var combat = new ID<BuiltinShipTag>("combat");
        var pick = GameApp.Rules.BuiltinShips.Where(b => b.Tags?.Contains(combat) == true).OrderBy(b => b.ID.ToString(), StringComparer.Ordinal)
            .FirstOrDefault(b =>
            {
                using var design = b.File.LoadShipBlueprints();
                return !design.BlueprintParts.Any(p => p.Rules.Components.OfType<Cosmoteer.Ships.Parts.Resources.FlexResourceGridRules>().Any());
            }) ?? throw new InvalidOperationException("every vanilla combat design has a storage part");
        var center = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships");
        var spawner = new Cosmoteer.Simulation.Stasis.StasisShipSpawner(sim, pick.ID, Autotest.ClearSpotNear(sim, center, 1500f, 200f), SpawnedShipFeatures.None, 7UL)
        {
            ObjectAllegiance = -3,
            InitToMax = false,
            SpawnCrew = false,
            // No "abandoned" label: the hulk loot roll (spec 1124) would replace its cargo.
            RandomHealthRange = new Halfling.Range<float>(0.2f, 0.5f),
        };
        spawner.Spawn(sim);
        var hulk = sim.Ships[spawner.ReservedObjectID] ?? throw new InvalidOperationException($"{pick.ID} did not spawn");
        _hulk = hulk.UniqueID;
        AddHulkFields();
        var others = hulk.Parts.Select(p => (p.Location, p.Health)).ToList();
        var bay = Hulks.EnsureHold(hulk, item) ?? throw new InvalidOperationException($"{pick.ID} took {item} without a new bay");
        if (hulk.Resources.AddResources(item, 1, excludeConstructionSinks: true) != 1) throw new InvalidOperationException($"the bay on {pick.ID} does not take {item}");
        _holdHeal = others.Sum(o => (hulk.Parts[o.Location]?.Health ?? 0f) - o.Health);
        Log.Info($"AUTOTEST bare wreck {pick.ID} id={hulk.UniqueID}: bay at {bay}, health added to other parts {_holdHeal}");
        Autotest.Wait(1);
    }

    /// <summary>
    /// The fields ev_hulk_&lt;resource&gt; (units in the test hulk's storage and tanks) and ev_hulk_kind_&lt;kind&gt; (1 while the test hulk
    /// has that loot kind). Added on first use, because rules load after Register.
    /// </summary>
    static void AddHulkFields()
    {
        foreach (var res in GameApp.Rules.Resources)
        {
            var rid = res.ID;
            Autotest.Fields[$"ev_hulk_{rid}"] = () => TestHulk().Resources.GetResourceTotal(rid, includeStored: true, includeCarried: false);
        }
        foreach (var kind in Hulks.Kinds)
        {
            string id = kind.ID;
            Autotest.Fields[$"ev_hulk_kind_{id}"] = () => _hulk is { } h && RequireRun().State.Events.Hulks.TryGetValue(h, out var st) && st.Kind == id ? 1 : 0;
        }
    }

    static readonly ID<SimObjectSpawner> CourierContactTag = new("hc_courier_contact");
    static readonly ID<MissionMetatype> CourierType = new("hc_c_courier");

    static IEnumerable<(MissionList List, Mission Mission)> CourierOffers(SimRoot sim)
    {
        foreach (var station in Cosmoteer.Ships.Special.SpaceStation.GetStations(sim, onlyOperating: false))
            if (station.GetProvidedMissions() is { } list)
                foreach (Mission m in list)
                    if (m.MetatypeID.Equals(CourierType)) yield return (list, m);
    }

    /// <summary>The contact of the accepted Courier Job, else the first contact in the system. A system can hold two (a rolled and a forced offer).</summary>
    /// <summary>The live station whose mission list has the Courier Job offer.</summary>
    static Ship CourierStation()
    {
        var mission = CourierOffers(RequireSim()).Select(o => o.Mission).FirstOrDefault()
            ?? throw new InvalidOperationException("no Courier Job offer in this system");
        return Cosmoteer.Ships.Special.SpaceStation.GetStations(RequireSim(), onlyOperating: false)
            .FirstOrDefault(s => s.GetProvidedMissions()?.ContainsMission(mission) == true).PhysicalShip
            ?? throw new InvalidOperationException("the Courier Job's station is not live");
    }

    static Cosmoteer.Modes.Career.Comms.CommMissionsTab MissionsTab() =>
        Contracts.ContractsUi.AcceptButtonPatch.LastTab?.TryGetTarget(out var tab) == true ? tab : throw new InvalidOperationException("no missions tab; ev_courier_ui first");

    static Cosmoteer.Game.ObjectID? _markedContact; // static-state: autotest courier contact handle
    static Mission? _acceptedCourier; // static-state: autotest accepted courier mission handle
    static ID<Cosmoteer.Resources.ResourceRules>? _selectedItem; // static-state: autotest selected item resource ID

    /// <summary>The player that a test command acts for: the "as" player inside the sim, else the local player.</summary>
    static int ActingPlayer() => Autotest.SimPlayer ?? RequireRun().Game.LocalPlayerIndex; // determinism: autotest helper resolves local acting player

    /// <summary>The acting player's first vanilla sensor array, by ship ID and part location.</summary>
    static Cosmoteer.Ships.Parts.Part? SensorArray(SimRoot sim) =>
        PlayerShips(sim).SelectMany(s => s.Parts.OrderBy(x => x.Location.X).ThenBy(x => x.Location.Y)).FirstOrDefault(x => x.Rules.ID == PatrolListen.SensorArrayId);

    static IEnumerable<Ship> PlayerShips(SimRoot sim) =>
        Vaults.HumanShips(sim).Where(s => s.Metadata.PlayerIndex == ActingPlayer()).OrderBy(s => s.UniqueID);

    /// <summary>The acting player's first storage part, by ship ID and part location, that holds a unit of the item.</summary>
    static Cosmoteer.Ships.Parts.Part? ItemPart(SimRoot sim, ID<Cosmoteer.Resources.ResourceRules> item) =>
        PlayerShips(sim).SelectMany(s => s.Parts.OrderBy(x => x.Location.X).ThenBy(x => x.Location.Y)).FirstOrDefault(x => ItemActions.Holds(x, item));

    static SimQueries.TaggedShip CourierContact(SimRoot sim)
    {
        var contacts = SimQueries.TaggedShips(sim, CourierContactTag);
        if (contacts.Count == 0) throw new InvalidOperationException("no courier contact in this system");
        var accepted = HandOvers.Open(RequireRun()).Select(o => (Cosmoteer.Game.ObjectID?)o.Contact).FirstOrDefault();
        if (accepted is not { } id) return contacts[0];
        int i = contacts.FindIndex(c => c.Id == id);
        return i >= 0 ? contacts[i] : throw new InvalidOperationException($"the accepted job's contact {id} is not in this system");
    }

    static (Content.HandOverRun Run, Content.StepContext Context) Recovering() =>
        Content.HandOverRun.Running(RequireRun()).Where(x => x.Run.Recovering(x.Context)).Select(x => ((Content.HandOverRun, Content.StepContext)?)x).LastOrDefault()
            ?? throw new InvalidOperationException("no hand-over waits for its item to be recovered");

    /// <summary>Recover markers that show now.</summary>
    static List<Content.RecoverMarkers.ItemIndicator> RecoverMarks() =>
        [.. Cosmoteer.Simulation.ObjectIndicatorSource.GetAllInScene(RequireSim()).OfType<Content.RecoverMarkers.ItemIndicator>().Where(i => i.ShouldShowA(out _, out _) == true)];

    /// <summary>A hand-over in the log that has not ended, its turn or not: its contact, the ship to deliver, the item and the page.</summary>
    sealed record TestHandOver(Cosmoteer.Modes.Career.Missions.Objectives.ObjectiveTargetShip Contact, Cosmoteer.Game.ObjectID? Ship, ID<Cosmoteer.Resources.ResourceRules>? Item, string? Page);

    /// <summary>The hand-overs in the log that have not ended, in log order: goods deliveries and content hand-over steps whose spawns exist.</summary>
    static IEnumerable<TestHandOver> OpenHandOvers()
    {
        foreach (Mission m in RequireRun().Mode.Missions)
        {
            if (m.Completion != CompletionState.InProgress) continue;
            var goods = new List<GoodsObjective>();
            m.GetObjectives(goods);
            foreach (var g in goods.Where(g => g.Completion == CompletionState.InProgress)) yield return new(g.ContactShip, null, g.ResourceType, g.Page);
            if (Content.ContentObjective.Of(m) is not { Completion: CompletionState.InProgress, Plan: { } plan } content) continue;
            foreach (var step in content.StepsAhead(plan))
                if (step.Required is Content.HandOverStep h && content.Spawn(h.Contact)?.Ships.FirstOrDefault() is { } contact)
                    yield return new(contact, h.Ship is { } ship ? content.HullOf(ship) : null,
                        h.Item is { } item ? new ID<Cosmoteer.Resources.ResourceRules>(item.Value) : null, h.Page is { } page ? plan.PageId(page) : null);
        }
    }

    /// <summary>The open goods deliveries in the log, their turn or not, in log order.</summary>
    static IEnumerable<GoodsObjective> OpenGoods()
    {
        var found = new List<GoodsObjective>();
        foreach (Mission m in RequireRun().Mode.Missions) m.GetObjectives(found);
        return found.Where(o => o.Completion == CompletionState.InProgress);
    }

    /// <summary>The state of each hand-over of the mission, in tree order: its goods deliveries, then the hand-over steps of its content.</summary>
    static IEnumerable<CompletionState> HandOverStates(Mission m)
    {
        var goods = new List<GoodsObjective>();
        m.GetObjectives(goods);
        var states = goods.Select(g => g.Completion);
        return Content.ContentObjective.Of(m) is { Plan: { } plan } content
            ? states.Concat(plan.Tree.Flatten().Where(x => x.Step.Required is Content.HandOverStep).Select(x => content.TestStepState(x.Step)))
            : states;
    }

    /// <summary>The pending page as either surface shows it (the event window, or a carrier's comms), or the last result.</summary>
    static EventPage? CurrentView()
    {
        var run = RequireRun();
        if (run.State.Events.Pending is { } p) return EventView.Pending(run, RequireSim(), p, run.Game.LocalPlayerIndex); // determinism: autotest helper renders local event view
        return EventView.Current(run, RequireSim(), run.Game.LocalPlayerIndex, lastResultShown: int.MaxValue); // determinism: autotest helper renders local event view
    }

    /// <summary>The ship a comms test talks to: carrier (the pending page's ship), contact (the Courier Job's contact), station (nearest trade station), faction (nearest faction ship).</summary>
    static Ship CommsTarget(string which)
    {
        var sim = RequireSim();
        var caller = SimQueries.FirstHumanShip(sim) ?? throw new InvalidOperationException("no player ship");
        Ship? found = which switch
        {
            "carrier" => RequireRun().State.Events.Pending?.Carrier is { } id ? sim.Ships[id] : null,
            // The contact of an open hand-over in the log (any mission, its turn or not), else the Courier Job's contact.
            "contact" => OpenHandOvers().FirstOrDefault() is { } h ? h.Contact.TargetShip : CourierContact(sim).Live,
            "station" => sim.Ships.Where(s => EventHail.TargetOf(s, caller) == HailTarget.Station).MinBy(s => s.DetWorldCenter.DistanceSquaredTo(caller.DetWorldCenter)),
            "faction" => sim.Ships.Where(s => EventHail.TargetOf(s, caller) == HailTarget.FactionShip).MinBy(s => s.DetWorldCenter.DistanceSquaredTo(caller.DetWorldCenter)),
            _ => throw new InvalidOperationException($"unknown comms target '{which}' (carrier, contact, station, faction)"),
        };
        return found ?? throw new InvalidOperationException($"no live {which} ship for comms");
    }

    /// <summary>The Hot Cargo comms page of a target, as the dialogue tab builds it (vanilla part left out).</summary>
    static Ui.HailPage? CommsPage(string which)
    {
        var caller = SimQueries.FirstHumanShip(RequireSim()) ?? throw new InvalidOperationException("no player ship");
        return Ui.CommsHail.Page(caller, CommsTarget(which), vanilla: null);
    }

    static IEnumerable<(string Name, Func<double> Value)> Gauges()
    {
        yield return ("money", () => { var r = RequireRun(); return r.Game.GetPlayerState(r.Game.LocalPlayerIndex, deterministic: true).Money; }); // determinism: autotest gauge reads local player money
        yield return ("heat", () => RequireRun().State.Heat);
        yield return ("tech", () => Vaults.All(RequireSim()).Sum(g => g.Resources));
        yield return ("fame", () => RequireRun().Mode.PlayerFame);
        yield return ("crew", () => { var r = RequireRun(); return r.Game.HumanPlayersIndexes.Sum(RequireSim().Crew.CountCrewForPlayer); });
        // Missing health over all parts of the human ships.
        yield return ("damage", () => Vaults.HumanShips(RequireSim()).SelectMany(sh => sh.Parts).Sum(x => x.Rules.MaxHealth - x.Health));
        foreach (var res in GameApp.Rules.Resources)
        {
            var id = res.ID;
            yield return ($"res_{id}", () => Vaults.HumanShips(RequireSim()).Sum(s => s.Resources.GetResourceTotal(id, includeStored: true, includeCarried: false)));
            yield return ($"loose_{id}", () => RequireSim().Nuggets.Where(n => n.ResourceType == id).Sum(n => n.Quantity));
        }
    }

    static int Tagged(SimRoot sim, string tagName)
    {
        var tag = new ID<SimObjectSpawner>(tagName);
        return SimQueries.TaggedShips(sim, tag).Count;
    }

    /// <summary>Free radius around a test signal: ev_signal_goto puts the ships 600 out, and a signal wreck spawns on the signal. 1,200 found no spot in a crowded system.</summary>
    const float SignalRoom = 800f;

    static void SpawnSignal()
    {
        var sim = RequireSim();
        var mode = (CareerSimModeManager)sim.Mode;
        var tag = new ID<SimObjectSpawner>("hc_group_signal");
        var group = All(mode.SectorType.SystemGenerator.Spawners).OfType<SimObjectSpawner>().FirstOrDefault(s => s.Tags?.Contains(tag) == true)
            ?? throw new InvalidOperationException("signal spawner group not found in the sector generator; are the event rules loaded?");
        var at = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships");
        var oldSignals = Signals(sim).Select(d => d.UniqueID).ToHashSet();
        _abandonedAtSignal = sim.Ships.Where(s => s.HasLabel(Abandoned.Label)).Select(s => s.UniqueID).ToHashSet();
        // Test values for chance, count and distance, restored after, like the Missions test helper does. The signal goes on a clear
        // spot 3,000 from the fleet with room for a wreck and the ships around it: a spot next to a sun heat zone left no room for
        // ev_signal_goto, and a wreck there burned (mp:coop-economy on TestGalaxy, 2026-12-01).
        var spot = Autotest.ClearSpotNear(sim, at, 3000f, SignalRoom);
        var saved = (group.SpawnChance, group.Count, group.Distance, group.MinDistanceFromTags);
        try
        {
            (group.SpawnChance, group.Count, group.Distance, group.MinDistanceFromTags) = (1f, 1f, new Halfling.Range<float>(0f, 0f), null);
            new SimulationGenerator { Spawners = [group] }.Generate(sim, new FastRand(1234UL), loadInstantly: true, rootLoc: spot);
        }
        finally
        {
            (group.SpawnChance, group.Count, group.Distance, group.MinDistanceFromTags) = saved;
        }
        var spawned = Signals(sim).Where(d => !oldSignals.Contains(d.UniqueID)).ToList();
        if (spawned.Count != 1) throw new InvalidOperationException($"ev_signal made {spawned.Count} signal POIs, not 1");
        _signal = spawned[0].UniqueID;
        Log.Info($"AUTOTEST signal spawned; signals in system: {Signals(sim).Count()}");
        Autotest.Wait(1);
    }

    static IEnumerable<Cosmoteer.Simulation.Doodads.Doodad> Signals(SimRoot sim) => sim.Doodads.Where(d => d.Tags?.Contains(EventRunner.SignalTag) == true);

    static IEnumerable<SimSpawner> All(IEnumerable<SimSpawner> roots)
    {
        foreach (SimSpawner s in roots)
        {
            yield return s;
            if (s is SimObjectSpawner { SubSpawners: { } subs })
                foreach (SimSpawner sub in All(subs)) yield return sub;
        }
    }
}
