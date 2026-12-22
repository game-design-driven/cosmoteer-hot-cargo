using Cosmoteer;
using Cosmoteer.Crew;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling.Geometry;
using Halfling.Random;
using HotCargo.Core;
using HotCargo.Hunters;
using HotCargo.Tech;

namespace HotCargo.Events;

/// <summary>
/// Event simulation logic: triggers, conditions, outcome rolls and effects.
/// Everything here runs from deterministic sources only: Run.Hooks (sim tick, system switch, new run) and the choice MP input.
/// </summary>
public static class EventRunner
{
    public static readonly ID<SimObjectSpawner> SignalTag = new("hc_event_signal");
    static readonly ID<SimObjectSpawner> TradeStationTag = new("trade_station");
    static readonly ID<SimObjectSpawner> BuyerTag = new("hc_buyer");
    const float ProximityCheckSeconds = 0.5f;

    static EventsState State(Run run) => run.State.Events;

    /// <summary>
    /// Spec 70: a new run starts the cooldown, so no Arrival or Station event opens right at the start. Spec 69: the start system has
    /// no jump in, so its Arrival roll is set here, for when the cooldown ends.
    /// </summary>
    internal static void OnNewRun(Run run)
    {
        var s = State(run);
        var t = run.T.Events;
        double now = run.State.GameSeconds;
        s.LastEventSeconds = now;
        s.StartNode = run.Game.CurrentMapNode?.UniqueID ?? throw new InvalidOperationException("a new run has no map node");
        s.ArrivalDueSeconds = now + Math.Max(t.ArrivalDelaySeconds, t.CooldownSeconds);
    }

    /// <summary>Spec 69: the trigger chance here, higher in the run's first system.</summary>
    static float Chance(Run run, SimRoot sim, float chance) =>
        EventModel.TriggerChance(chance, State(run).StartNode is { } start && sim.MapNode?.UniqueID == start, run.T.Events.FirstSystemChanceFactor);

    internal static void OnSystemEntered(Run run, bool firstVisit)
    {
        var s = State(run);
        s.StationRolled.Clear();
        s.ArrivalDueSeconds = firstVisit ? run.State.GameSeconds + run.T.Events.ArrivalDelaySeconds : -1;
    }

    internal static void OnTick(Run run, SimRoot sim, double dt) => Guard(run, "event trigger", () =>
    {
        var t = run.T.Events;
        var s = State(run);
        if (sim != run.Game.Sim) return;
        if (!run.PagesAllowed(sim)) ClosePages(run, "no player ship with crew is here");
        // A page that closed another way (its carrier gone, an error) also brings the parked page back.
        RestoreParked(run);
        CheckWanted(run, sim);
        CheckCarrier(run, sim);
        double at = run.State.GameSeconds;
        // Hulk loot is world content, not an event page: it runs while events are off or a page waits.
        if (Math.Floor(at / ProximityCheckSeconds) != Math.Floor((at - dt) / ProximityCheckSeconds)) Errors.Guard("hulk loot", () => Hulks.Check(run, sim));
        // Spec S22-1: a hail that waits for an answer holds back only what would hail too: the Arrival and Station rolls wait for it.
        if (!t.Enabled || EventLibrary.LoadError is not null || s.Pending is { Carrier: null }) return;
        double now = run.State.GameSeconds;
        if (s.Pending is null && s.ArrivalDueSeconds >= 0 && now >= s.ArrivalDueSeconds)
        {
            s.ArrivalDueSeconds = -1;
            if (!TryCallback(run, sim)) TryTrigger(run, sim, EventTrigger.Arrival, Chance(run, sim, t.ArrivalEventChance), limited: true);
            return;
        }
        // Proximity checks run twice a game second. The step comes from game time, so every client checks on the same tick.
        if (Math.Floor(now / ProximityCheckSeconds) == Math.Floor((now - dt) / ProximityCheckSeconds)) return;
        if (PageFits(run, sim)) CheckSignals(run, sim);
        Abandoned.Check(run, sim);
        CheckStations(run, sim);
    });

    /// <summary>Spec S22-1: what the waiting page leaves room for. Sim state only, so every machine gives the same answer.</summary>
    internal static EventModel.PageRoom Room(Run run, SimRoot sim)
    {
        var s = State(run);
        return s.Pending is { } p
            ? new(Waits: true, EventHail.IsCarried(p), EventHail.OnScreen(sim, p), s.Parked is not null)
            : new(Waits: false, Carried: false, OnScreen: false, s.Parked is not null);
    }

    /// <summary>
    /// True when a page can open now, with the waiting hail parked behind it. A page that brings its own carrier is a hail itself: it never
    /// parks another one, because then an unanswered hail would hide the first one.
    /// </summary>
    internal static bool PageFits(Run run, SimRoot sim, EventRules? page = null) =>
        Room(run, sim).ForPage && (State(run).Pending is null || page is null || page.Carrier.Length == 0);

    /// <summary>
    /// Spec 470, 471: when the players are wanted (vanilla) and heat reached WantedWarningMinStage, a warning names the ways out,
    /// and a Wanted event (a way to clear wanted) may open. Runs in the sim tick; the warning itself is UI only.
    /// </summary>
    static void CheckWanted(Run run, SimRoot sim)
    {
        var s = State(run);
        var wanted = ((Cosmoteer.Modes.Career.CareerSimModeManager)sim.Mode).Wanted;
        var (fire, warnedNow) = EventModel.WantedWarning(wanted.IsLocalPlayerWanted, run.State.StagesStarted, run.T.Events.WantedWarningMinStage, s.WantedWarned);
        s.WantedWarned = warnedNow;
        if (!fire) return;
        var factions = wanted._wantedShips.Keys.Select(f => GameApp.Rules.GetFactionRules(f).NameKey.Text).ToList();
        Log.Info($"events: wanted by {string.Join(", ", factions)} at heat stage {run.State.StagesStarted}");
        EventText.ShowWantedWarning(run.Game, string.Join(", ", factions));
        var t = run.T.Events;
        if (t.Enabled && EventLibrary.LoadError is null && PageFits(run, sim)) TryTrigger(run, sim, EventTrigger.Wanted, t.WantedEventChance, limited: false);
    }

    /// <summary>Spec 770: a carried page closes when its ship is gone (destroyed, or left behind in another system).</summary>
    static void CheckCarrier(Run run, SimRoot sim)
    {
        var s = State(run);
        // Spec S22-2: a parked page closes with its ship too. The page in front of it keeps the event window, so the chat says why.
        if (s.Parked is { } parked && CarrierLost(run, sim, parked, out string? parkedText))
        {
            s.Parked = null;
            MultiChoice.MultiChoices.Clear(run, EventsMultiDomain.Name, parked.Serial);
            if (parkedText is not null) Ui.UxKit.ChatLine(run.Game, parkedText);
        }
        if (s.Pending is not { Carrier: { } carrier } p) return;
        if (p.HailDue && EventHail.TryHail(sim, carrier)) p.HailDue = false;
        if (!CarrierLost(run, sim, p, out string? text)) return;
        s.Pending = null;
        if (text is not null) s.LastResult = new EventResult { Serial = p.Serial, Title = EventLibrary.Get(p.EventId).Title, Text = text };
    }

    /// <summary>True when the page's carrier can no longer show it. text: what the players read, or null when they left the carrier behind.</summary>
    static bool CarrierLost(Run run, SimRoot sim, PendingEvent p, out string? text)
    {
        text = null;
        if (p.Carrier is not { } carrier) return false;
        bool alive = EventHail.CarrierAlive(sim, carrier);
        // A station that starts to refuse calls (factions, spec 657) closes its page too, so the page never waits forever.
        bool refuses = alive && sim.Ships[carrier] is { } ship && Factions.FactionsArea.Refuses(run, null, ship);
        if (alive && !refuses) return false;
        // Left behind in another system (no ship here): the players chose to leave, so the page closes with no result page.
        // A result page on arrival named an offer the players no longer had in mind (playtest 2026-11-13).
        if (p.CarrierNode is { } node && !node.Equals(sim.NodeId()))
        {
            Log.Info($"event {p.EventId}: its carrier stayed in another system, the page closes");
            return true;
        }
        text = refuses ? Cosmoteer.Localization.Strings.GetText("HotCargoEvents/CarrierRefuses")
            : sim.Ships[carrier] is { } wreck ? Cosmoteer.Localization.Strings.FormatText("HotCargoEvents/CarrierDestroyedFmt", wreck.Metadata.PlainShipName)
            : Cosmoteer.Localization.Strings.GetText("HotCargoEvents/CarrierGone");
        Log.Info($"event {p.EventId}: its carrier is {(refuses ? "refusing calls" : "destroyed")}, the page closes");
        return true;
    }

    /// <summary>A human ship that reaches a signal POI removes it and opens a Signal event.</summary>
    static void CheckSignals(Run run, SimRoot sim)
    {
        float r2 = run.T.Events.SignalTriggerDistance * run.T.Events.SignalTriggerDistance;
        var ships = sim.Ships.HumanPlayerSignificantShips.ToList();
        foreach (var doodad in sim.Doodads.Where(d => d.Tags?.Contains(SignalTag) == true).OrderBy(d => d.UniqueID).ToList())
        {
            if (!ships.Any(sh => sh.DetWorldCenter.DistanceSquaredTo(doodad.Location) <= r2)) continue;
            sim.Doodads.Remove(doodad, dispose: true);
            Log.Info($"signal reached at {doodad.Location}");
            TryTrigger(run, sim, EventTrigger.Signal, chance: 1f, limited: false, signalAt: doodad.Location);
            return;
        }
    }

    /// <summary>
    /// The first trade station that a human ship comes near in a system visit rolls one Station event.
    /// The first one in a system for the whole run also rolls the content station-visit offers (spec 85, the Courier Job).
    /// </summary>
    static void CheckStations(Run run, SimRoot sim)
    {
        var s = State(run);
        ObjectID node = sim.MapNode?.UniqueID ?? throw new InvalidOperationException("sim has no map node");
        if (s.StationRolled.Contains(node) && s.CourierNodes.Contains(node)) return;
        float r = run.T.Events.StationTriggerDistance;
        var ships = sim.Ships.HumanPlayerSignificantShips.ToList();
        // A station that refuses calls (factions, spec 657) cannot carry a page, so it does not count.
        Ship? station = sim.Ships.FirstOrDefault(st => st.HasTag(TradeStationTag) && !st.HasTag(BuyerTag) && !st.IsJunk
            && ships.Any(sh => sh.DetWorldBoundingCircle.DistanceTo(st.DetWorldBoundingCircle) <= r)
            && !Factions.FactionsArea.Refuses(run, null, st));
        if (station is null) return;
        if (s.CourierNodes.Add(node) && !TestHarness.MissionsOff(run.Game))
            (ContentOffers.StationVisited ?? throw new InvalidOperationException("the content station-visit offers are not bound"))(run, sim, station, false);
        // Spec S22-1: a Station event hails, so its roll waits while another hail waits for an answer.
        if (s.Pending is not null) return;
        // Spec 69: in the run's first system the Station roll waits for the start cooldown, so a station next to the start does not use it up.
        if (node.Equals(s.StartNode) && !s.StationRolled.Contains(node)
            && !EventModel.CooldownOver(run.State.GameSeconds, s.LastEventSeconds, run.T.Events.CooldownSeconds)) return;
        // Spec 768: a Station event is carried by that station. It hails the players, and its comms show the page.
        if (s.StationRolled.Add(node))
            TryTrigger(run, sim, EventTrigger.Station, Chance(run, sim, run.T.Events.StationEventChance), limited: true, carrier: station.UniqueID);
    }


    /// <summary>
    /// Spec 2504, 2505: the Arrival point of a new sector first tries a callback, while the big event pacer allows one. An Arrival point
    /// comes once per sector (the first visit of a system), so a sector gets at most one callback. True when a callback page opened.
    /// </summary>
    static bool TryCallback(Run run, SimRoot sim)
    {
        // No memory to recall: no roll, so the sim random stream of a run without memories stays as it was.
        if (!State(run).Memories.Any(m => !m.Recalled)) return false;
        if (!Pursuit.Pacer.MayStart(run, Pursuit.PacedKinds.Callback))
        {
            Log.Info($"events: callback held by the pacer ({Pursuit.Pacer.Verdict(run, Pursuit.PacedKinds.Callback)})");
            return false;
        }
        // Spec 2504: the chance is the picked callback's own (CallbackChance of the page), rolled after the pick.
        if (!TryTrigger(run, sim, EventTrigger.Callback, chance: 1f, limited: true)) return false;
        Pursuit.Pacer.Started(run, Pursuit.PacedKinds.Callback);
        return true;
    }

    /// <summary>
    /// Rolls the chance, then picks an eligible event of the trigger by weight and opens it. True when a page opened or a signal wreck
    /// spawned. limited: the cooldown and the per-system cap apply (Arrival, Station and Callback). signalAt: the reached signal.
    /// </summary>
    static bool TryTrigger(Run run, SimRoot sim, EventTrigger trigger, float chance, bool limited, ObjectID? carrier = null, Vector2? signalAt = null)
    {
        var t = run.T.Events;
        var s = State(run);
        ObjectID node = sim.MapNode?.UniqueID ?? throw new InvalidOperationException("sim has no map node");
        float roll = sim.Rand.Single();
        if (roll >= chance) { Log.Info($"events: {trigger} roll {roll:0.00} >= chance {chance:0.00}, no event"); return false; }
        if (limited && !EventModel.CooldownOver(run.State.GameSeconds, s.LastEventSeconds, t.CooldownSeconds))
        {
            Log.Info($"events: {trigger} skipped, cooldown");
            return false;
        }
        if (limited && s.NodeEvents.GetValueOrDefault(node) >= t.MaxEventsPerSystem)
        {
            Log.Info($"events: {trigger} skipped, {t.MaxEventsPerSystem} events in this system already");
            return false;
        }
        var snapshot = Snap(run, sim, RichestHumanMoney(run), run.CurrentTier, CurrentTechValue(run));
        // Spec 1813: an event that brings its own carrier waits for a working player ship.
        bool carrierOk = carrier is not null || EventHail.CanSpawnCarrier(sim);
        var candidates = EventLibrary.InOrder.Where(e => e.Trigger == trigger && (carrierOk || e.Carrier.Length == 0) && PageFits(run, sim, e) && Eligible(run, e, snapshot)).ToList();
        var weights = candidates.Select(e => EventModel.EffectiveWeight(e.Weight, e.WeightPerHeat, e.WeightPerTech, run.State.Heat, run.State.FleetTech)
            * (e.Offer == OfferKind.None ? 1f : Math.Max(0f, t.ResearchWeightScale))).ToList();
        int pick = EventModel.PickWeighted(weights, sim.Rand.Single());
        // Test only: a forced event opens even when it is not eligible now (a Hunter Wreck in sector 1). The roll above still runs.
        EventRules? chosen = pick >= 0 ? candidates[pick] : null;
        if (run.Test.EventForcedPick is { } forced && EventLibrary.Get(forced) is { } f && f.Trigger == trigger) (chosen, run.Test.EventForcedPick) = (f, null);
        if (chosen is null) { Log.Info($"events: no eligible {trigger} event"); return false; }
        if (chosen.Recalls != MemoryKind.None && sim.Rand.Single() is var own && own >= chosen.CallbackChance)
        {
            Log.Info($"events: callback {chosen.ID} roll {own:0.00} >= its chance {chosen.CallbackChance:0.00}, no event");
            return false;
        }
        // Spec 2353: a signal wreck is world content, not a page, so it starts no cooldown.
        if (chosen.Wreck.Length > 0)
        {
            s.Seen[chosen.ID] = s.Seen.GetValueOrDefault(chosen.ID) + 1;
            Hulks.SpawnSignalWreck(run, sim, Hulks.Kind(chosen.Wreck), signalAt ?? throw new InvalidOperationException($"signal wreck {chosen.ID} without a signal"));
            return true;
        }
        // Every triggered event starts the cooldown, so an Arrival or Station event does not follow right after another dialog.
        s.LastEventSeconds = run.State.GameSeconds;
        if (limited) s.NodeEvents[node] = s.NodeEvents.GetValueOrDefault(node) + 1;
        return Open(run, sim, chosen, lead: "", carrier, carrierHails: carrier is not null, park: true);
    }

    /// <summary>A trigger without the cooldown and the per-system cap: Relic (the player chose to fly there).</summary>
    internal static void TriggerUnlimited(Run run, SimRoot sim, EventTrigger trigger, float chance) =>
        _ = TryTrigger(run, sim, trigger, chance, limited: false);

    /// <summary>
    /// True when the event may open now: under its run limit, under its category limit, and its need is met.
    /// The Unavoidable count comes from the seen counts, so it needs no saved state of its own.
    /// </summary>
    public static bool Eligible(Run run, EventRules e, Snapshot snapshot)
    {
        var s = State(run);
        if (e.Need is { HeatBuyOpen: true } && !run.HeatBuyOpen()) return false;
        if (!EventModel.UnderRunLimit(s.Seen.GetValueOrDefault(e.ID), e.MaxPerRun)) return false;
        if (e.Category == EventCategory.Unavoidable)
        {
            int seen = EventLibrary.InOrder.Where(x => x.Category == EventCategory.Unavoidable).Sum(x => s.Seen.GetValueOrDefault(x.ID));
            if (seen >= run.T.Events.MaxUnavoidablePerRun) return false;
        }
        if (!ResearchOffers.Possible(run, e.Offer, run.CurrentTier, CurrentTechValue(run))) return false;
        if (e.Recalls != MemoryKind.None && (Memories.Pick(run, e.Recalls) < 0
            || MemoryModel.KindUsed(EventLibrary.InOrder.Where(x => x.Recalls != MemoryKind.None).Select(x => (x.Recalls, s.Seen.GetValueOrDefault(x.ID))), e.Recalls)))
            return false;
        return EventModel.FirstUnmet(ToNeed(run, e.Need, run.CurrentTier, CurrentTechValue(run)), snapshot) is null;
    }

    /// <summary>Opens an event page. Public for the autotest command that forces an event.</summary>
    /// <summary>
    /// carrier: the ship whose comms show the page (spec 767, 768). Without one, an event with a Carrier spawn gets its own ship, which
    /// hails when CarrierHails is on. carrierHails: the given carrier hails the players (a station event).
    /// park: a page that waits now goes behind this one and comes back when this one closes (spec 2383, S22-1). The caller checks that it
    /// fits (PageFits, or PageRoom.ForHandOver). Without it, this page replaces the waiting one.
    /// </summary>
    /// <returns>False when the page cannot open: it needs its own carrier and the players have no working ship (spec 1813).</returns>
    public static bool Open(Run run, SimRoot sim, EventRules e, string lead, ObjectID? carrier = null, bool carrierHails = false, bool park = false)
    {
        if (e.Wreck.Length > 0) throw new InvalidOperationException($"event {e.ID} is a signal wreck (spec 2353): it has no page");
        if (!run.PagesAllowed(sim))
        {
            Log.Info($"event {e.ID} not opened: the run ended or no player ship with crew is here");
            return false;
        }
        var s = State(run);
        if (carrier is null && e.Carrier.Length > 0 && !EventHail.CanSpawnCarrier(sim))
        {
            Log.Info($"event {e.ID} not opened: its carrier needs a working player ship, and there is none");
            return false;
        }
        // Spec 2503: a callback recalls the oldest memory of its kind. Checked before any state changes.
        Memory? recall = null;
        if (e.Recalls != MemoryKind.None)
        {
            int index = Memories.Pick(run, e.Recalls);
            recall = index >= 0 ? s.Memories[index] : throw new InvalidOperationException($"callback {e.ID} opened with no {e.Recalls} memory to recall");
        }
        if (park && s.Pending is { } waiting)
        {
            if (!Room(run, sim).ForHandOver) throw new InvalidOperationException($"event {e.ID} opened over page {waiting.EventId}, which cannot be parked now");
            s.Parked = waiting;
            Log.Info($"event page {waiting.EventId} serial {waiting.Serial} waits behind {e.ID}");
        }
        s.Seen[e.ID] = s.Seen.GetValueOrDefault(e.ID) + 1;
        s.Pending = new PendingEvent
        {
            EventId = e.ID,
            Serial = ++s.LastSerial,
            Seed = sim.Rand.UInt64(),
            Tier = run.CurrentTier,
            TechValue = CurrentTechValue(run),
            Heat = run.State.Heat,
            Lead = lead,
        };
        ResearchOffers.Fill(run, s.Pending, e.Offer);
        if (recall is { } memory)
        {
            memory.Recalled = true;
            s.Pending.Recall = memory.Copy();
            if (e.JoinDeal) FillJoinDeal(run, s.Pending, memory);
        }
        if (carrier is null && e.Carrier.Length > 0)
        {
            carrier = EventHail.SpawnCarrier(sim, e, s.Pending.Seed) ?? throw new InvalidOperationException("no working player ship after the check");
            carrierHails = e.CarrierHails;
            // Spec 2503: the ship that comes back carries the name of the ship in the memory. Limit: its hull is a new ship from the
            // carrier spawn, not the old design. Revisit if players expect the same hull.
            if (recall is not null && sim.Ships[carrier.Value] is { } back) back.Metadata.PlainShipName = recall.Ship;
        }
        s.Pending.Carrier = carrier;
        s.Pending.CarrierNode = carrier is null ? null : sim.NodeId();
        s.Pending.HailDue = s.Pending.Hails = carrier is not null && carrierHails;
        if (carrier is { } c && carrierHails) EventText.ShowCalling(run.Game, sim.Ships[c]?.Metadata.PlainShipName ?? e.Title);
        Log.Info($"event opened: {e.ID} serial {s.Pending.Serial} tier {s.Pending.Tier} heat {run.State.Heat:0.0} tech {run.State.FleetTech}");
        return true;
    }

    /// <summary>Salt of the join deal roll (spec 2506), so it does not share a draw with the outcome rolls.</summary>
    const ulong JoinSalt = 0x4A4F_494E_0000UL;

    /// <summary>
    /// Spec 2506: the join deal of a spared crew. The standing with the memory's faction (the diplomacy reputation share, −1 to 1; 0 for no
    /// faction) sets the free-join chance; a roll from the page seed decides; a join that is not free costs a share of the Join Request price.
    /// </summary>
    static void FillJoinDeal(Run run, PendingEvent p, Memory m)
    {
        var t = run.T.Events;
        float reputation = m.Faction.Length == 0 ? 0f
            : Diplomacy.DiplomacyModel.ReputationShare(run.Mode.GetFactionReputation(new ID<Cosmoteer.Factions.FactionRules>(m.Faction)), run.T.Diplomacy.ReputationScale);
        p.JoinFreeChance = MemoryModel.JoinFreeChance(reputation, t.CallbackJoinFreeBase, t.CallbackJoinFreePerReputation);
        bool free = new FastRand(p.Seed, JoinSalt).Single() < p.JoinFreeChance;
        float units = MemoryModel.JoinUnits(free, EventLibrary.JoinRequestUnits(EventLibrary.Events), t.CallbackJoinPriceShare);
        p.JoinPrice = Credits(run, units, 0f, p.Tier, p.TechValue);
        Log.Info($"join deal: standing {reputation:0.00} with {(m.Faction.Length > 0 ? m.Faction : "no faction")}, free chance {p.JoinFreeChance:0.00} -> {(free ? "free" : $"{p.JoinPrice} credits")}");
    }

    /// <summary>
    /// Applies a choice of the pending page. Called from the choice MP input on every client, and from a test command.
    /// Ignores the input when the page changed (another player chose first) or the chooser cannot pay.
    /// forcedOutcome: test only, picks that outcome instead of rolling.
    /// </summary>
    public static void Choose(Run run, SimRoot sim, int playerIndex, int serial, int choiceIndex, int forcedOutcome = -1) =>
        Guard(run, "event choice", () => ChooseNow(run, sim, playerIndex, serial, choiceIndex, forcedOutcome));

    /// <summary>Choose without the guard, so a test gets the exception (the content smoke test, spec 2665).</summary>
    /// <returns>The unmet need when the chooser cannot take the choice now; else null.</returns>
    internal static Unmet? ChooseNow(Run run, SimRoot sim, int playerIndex, int serial, int choiceIndex, int forcedOutcome)
    {
        var s = State(run);
        if (run.State.Result != RunResult.Running) return null;
        if (s.Pending is not { } p || p.Serial != serial)
        {
            Log.Info($"event choice ignored: serial {serial} is not the pending page");
            return null;
        }
        var e = EventLibrary.Get(p.EventId);
        if (choiceIndex < 0 || choiceIndex >= e.Choices.Length) throw new InvalidOperationException($"event {e.ID} has no choice {choiceIndex}");
        var choice = e.Choices[choiceIndex];
        int money = run.Game.GetPlayerState(playerIndex, deterministic: true).Money;
        var snapshot = PageSnap(run, sim, money, p);
        var picks = choice.IsSubmit ? Picks(run, e, serial) : [];
        if (ChoiceUnmet(run, choice, p, picks, snapshot) is { } unmet)
        {
            Log.Info($"event choice ignored: {e.ID} choice {choiceIndex + 1} needs {unmet}");
            // UI only, for the player who clicked: the choice did nothing, so say why.
            if (playerIndex == run.Game.LocalPlayerIndex) Ui.UxKit.ChatLine(run.Game, EventText.Reason(unmet)); // determinism: chat refusal line for the local player only
            return unmet;
        }
        var lines = new List<string>();
        PayCost(run, sim, playerIndex, choice.Cost, p, lines);
        foreach (var pick in picks) PayPick(run, sim, playerIndex, pick, p, lines);
        // Spec 811: a selected Sure option takes the first outcome without a roll.
        int outcomeIndex = forcedOutcome >= 0 ? forcedOutcome : picks.Any(k => k.Rules.Sure) ? 0 : RollOutcome(run, choice, p.Seed, choiceIndex);
        if (outcomeIndex < 0 || outcomeIndex >= choice.Outcomes.Length) throw new InvalidOperationException($"event {e.ID} choice {choiceIndex + 1} has no outcome {outcomeIndex}");
        var outcome = choice.Outcomes[outcomeIndex];
        if (choice.ScaleByPoints) outcome = outcome.Scaled(PointsOf(picks), p.Tier, all: false);
        Log.Info($"event choice: {e.ID} choice {choiceIndex + 1} outcome {outcomeIndex + 1} by player {playerIndex}"
            + (picks.Count > 0 ? $", options {string.Join(" ", picks.Select(k => $"{k.Index + 1}x{k.Units:0.##}"))}" : ""));
        s.Pending = null;
        foreach (var pick in picks) ApplyPick(run, sim, playerIndex, pick, p, lines);
        if (picks.Count > 0) MultiChoice.MultiChoices.Clear(run, EventsMultiDomain.Name, serial);
        p.PickedUnits = picks.Sum(k => k.Units);
        // Spec 2230: a paid heat cut works by the shared factor and counts as a buy. The buy that closes the cuts says so in the chat.
        bool paidCut = IsPaidHeatCut(choice, picks) && outcome.Heat < 0f;
        ApplyOutcome(run, sim, playerIndex, outcome, p, lines, paidCut ? run.HeatBuyFactor() : 1f);
        if (paidCut)
        {
            run.CountHeatBuy();
            Log.Info($"heat buy: {e.ID} choice {choiceIndex + 1}; recent buys {run.State.HeatBuys:0.00}, factor now {run.HeatBuyFactor():0.00}");
            if (!run.HeatBuyOpen()) Run.OnNextFrame(() => Ui.UxKit.ChatLine(run.Game, Cosmoteer.Localization.Strings.GetText("HotCargoEvents/HeatBuyClosedChat")));
        }
        // Tokens fill after the effects, so a text sees the counts that the choice left.
        string outcomeText = EventText.Fill(outcome.Text, Vaults.CountFleetTech(sim), p);
        if (outcome.Next.Length > 0)
        {
            string lead = string.Join("\n", new[] { outcomeText }.Concat(lines).Where(l => l.Length > 0));
            // A follow-up page stays on the ship that carried this one.
            Open(run, sim, EventLibrary.Get(outcome.Next), lead, p.Carrier);
        }
        else
        {
            s.LastResult = new EventResult { Serial = serial, Title = e.Title, Text = outcomeText, Lines = [.. lines] };
        }
        OutcomeChosen?.Invoke(run, sim, serial, playerIndex, outcome);
        RestoreParked(run);
        return null;
    }

    /// <summary>
    /// Spec 474: closes the waiting page and the parked page, with no result page. At the run end (the RunEnded hook) and while no
    /// player ship with crew is here (the tick). Sim logic, so every machine closes the same page.
    /// </summary>
    internal static void ClosePages(Run run, string why)
    {
        var s = State(run);
        if (s.Pending is null && s.Parked is null) return;
        Log.Info($"event pages closed ({why}): {s.Pending?.EventId ?? "none"} waiting, {s.Parked?.EventId ?? "none"} parked");
        if (s.Pending is { } p) MultiChoice.MultiChoices.Clear(run, EventsMultiDomain.Name, p.Serial);
        s.Pending = null;
        s.Parked = null;
    }

    /// <summary>
    /// Spec 2383, S22-2: once no page waits, the parked page comes back. Its ship hails again, because a vanilla hail rings only for
    /// AIHailDuration (10 s) and the players could not answer it meanwhile. Sim logic.
    /// </summary>
    internal static void RestoreParked(Run run)
    {
        var s = State(run);
        if (s.Pending is not null || s.Parked is not { } parked) return;
        s.Pending = parked;
        s.Parked = null;
        parked.HailDue = parked.Hails;
        Log.Info($"event page {parked.EventId} serial {parked.Serial} waits again");
    }

    /// <summary>
    /// Runs inside Choose after an outcome applied. Arguments: run, sim, serial of the page that was chosen on, the choosing player, the outcome.
    /// A follow-up page (Next) is already pending. The Chains area reads ChainResult here.
    /// </summary>
    public static event Action<Run, SimRoot, int, int, OutcomeRules>? OutcomeChosen;

    static int RollOutcome(Run run, ChoiceRules choice, ulong seed, int choiceIndex)
    {
        if (run.Test.EventForcedOutcome is { } forced)
        {
            run.Test.EventForcedOutcome = null;
            if (forced >= choice.Outcomes.Length) throw new InvalidOperationException($"forced outcome {forced + 1} of {choice.Outcomes.Length}");
            Log.Info($"event roll forced -> outcome {forced + 1}");
            return forced;
        }
        var weights = choice.Outcomes.Select(o => EventModel.EffectiveWeight(o.Weight, o.WeightPerHeat, o.WeightPerTech, run.State.Heat, run.State.FleetTech)).ToList();
        float roll = new FastRand(seed, (ulong)choiceIndex + 1).Single();
        int pick = EventModel.PickWeighted(weights, roll);
        if (pick < 0) throw new InvalidDataException("all outcome weights are 0 at this heat and tech; fix the weights of the page");
        Log.Info($"event roll {roll:0.000} over weights [{string.Join(", ", weights.Select(w => w.ToString("0.##")))}] -> outcome {pick + 1}");
        return pick;
    }

    // ---- Conditions

    public static long CurrentTechValue(Run run) => run.TechValue();

    /// <summary>The most money one human player has. In co-op each player has own money and any player can pick a choice.</summary>
    static int RichestHumanMoney(Run run) =>
        run.Game.HumanPlayersIndexes.Max(i => run.Game.GetPlayerState(i, deterministic: true).Money);

    /// <summary>Credits of an amount in event money units at a tier, with the economy and Hot Cargo reward factors.</summary>
    public static int Credits(Run run, float units, float techUnits, int tier, long techValue)
    {
        var t = run.T.Events;
        float factor = run.Mode.EconDifficulty.MoneyRewardFactor * run.T.Journey.RewardScale;
        return EventModel.Credits(units * t.MoneyScale, GameData.StandardMissionMoney(tier), factor, techUnits * t.MoneyScale, techValue, Math.Max(1, t.MoneyRoundTo));
    }

    public static int FameAmount(Run run, float units, int tier) =>
        (int)MathF.Round(units * run.T.Events.FameScale * run.StandardMissionFamePaid(tier));

    public static Need ToNeed(Run run, NeedRules? n, int tier, long techValue) => n is null ? new Need() : new Need
    {
        Money = Credits(run, n.Money, 0f, tier, techValue),
        Tech = n.Tech,
        VaultSpace = n.VaultSpace,
        Crew = n.Crew,
        Bunks = n.Bunks,
        MinHeat = n.MinHeat,
        MaxHeat = n.MaxHeat,
        MinSector = n.MinSector,
        MaxSector = n.MaxSector,
        Resources = n.Resources.Select(r => (r.ID, r.At(tier))).ToList(),
        Parts = n.Parts,
        Flags = n.Flags,
        NotFlags = n.NotFlags,
        FlagAges = n.FlagAges.Select(f => (f.Flag, f.MinSectors)).ToList(),
        MinSectorsLeft = n.MinSectorsLeft,
        MaxSectorsLeft = n.MaxSectorsLeft,
        Wanted = n.Wanted,
    };

    /// <summary>The need of a choice plus its sure cost.</summary>
    public static Need ChoiceNeed(Run run, ChoiceRules c, PendingEvent p)
    {
        var need = ToNeed(run, c.Need, p.Tier, p.TechValue);
        if (c.Cost is not { } cost) return need;
        return EventModel.Plus(need, CostCredits(run, cost, p), cost.Tech + (cost.OfferUnits ? p.OfferUnits : 0), cost.Crew, cost.Resources.Select(r => (r.ID, r.At(p.Tier))));
    }

    /// <summary>Credits of a sure money cost, with the heat part from when the page opened.</summary>
    public static int CostCredits(Run run, CostRules cost, PendingEvent p) =>
        Credits(run, EventModel.HeatScaledUnits(cost.Money, cost.MoneyPerHeat, p.Heat), 0f, p.Tier, p.TechValue)
        + (cost.JoinDeal ? p.JoinPrice >= 0 ? p.JoinPrice : throw new InvalidOperationException($"event {p.EventId}: Cost.JoinDeal on a page without a join price") : 0);

    /// <summary>The fleet as a pending page's choices see it: Snap with the page's tier and tech value.</summary>
    public static Snapshot PageSnap(Run run, SimRoot sim, int money, PendingEvent p) => Snap(run, sim, money, p.Tier, p.TechValue);

    /// <summary>The fleet as conditions see it. Money is the given player's; everything else is the whole human fleet in this system.</summary>
    public static Snapshot Snap(Run run, SimRoot sim, int money, int tier, long techValue)
    {
        var ships = Vaults.HumanShips(sim).ToList();
        // Spec 2382: stored or carried by the players' crew, the same rule as the cost (ChangeResource) and the hand-over checks.
        var resources = FleetHold.AllUnits(sim);
        var vaults = Vaults.All(sim);
        return new Snapshot
        {
            Money = money,
            Tech = vaults.Sum(g => g.Resources),
            VaultSpace = vaults.Sum(g => g.MaxResources - g.Resources),
            Crew = run.Game.HumanPlayersIndexes.Sum(sim.Crew.CountCrewForPlayer),
            // A ship can hold more crew than its bunks (it lost crew quarters): it has no free bunk, not a negative count.
            Bunks = ships.Sum(sh => Math.Max(0, sh.Crew.RemainingCrewCapacity)),
            Heat = run.State.Heat,
            Sector = run.State.SectorIndex,
            Resources = resources,
            Parts = ships.SelectMany(sh => sh.Parts).Select(pt => pt.Rules.ID.ToString()).ToHashSet(),
            Flags = State(run).Flags,
            FlagSectors = State(run).FlagSectors,
            SectorsLeft = run.Steps - run.Step,
            Wanted = ((Cosmoteer.Modes.Career.CareerSimModeManager)sim.Mode).Wanted.IsLocalPlayerWanted,
        };
    }

    // ---- Page options (spec 810 to 812)

    /// <summary>A selected option of a page's shared draft: its index (the multiselect option ID), its rules, slider steps and units.</summary>
    public sealed record OptionPick(int Index, OptionRules Rules, int Steps, float Units);

    /// <summary>What one pick pays: credits from the chooser, crates, crew who leave, crew on hand who stay, and a resource amount.</summary>
    public readonly record struct Pay(int Money, int Tech, int Crew, int CrewWork, int Resource);

    /// <summary>The selected options of the page with this serial, from the shared draft (values kept in each option's range).</summary>
    public static List<OptionPick> Picks(Run run, EventRules e, int serial)
    {
        var options = OptionsOf(run, e, serial);
        return MultiChoice.MultiChoices.Draft(run, EventsMultiDomain.Name, serial)
            .Where(d => d.Option >= 0 && d.Option < options.Length)
            .Select(d => new OptionPick(d.Option, options[d.Option], d.Value, d.Value * options[d.Option].StepUnits))
            .ToList();
    }

    /// <summary>
    /// Spec 2384: the page's options, with Resource = "@handover" resolved from the open goods hand-over of the page's contact: its
    /// resource, from 1 to the units still open. Throws when such a page waits without one.
    /// </summary>
    public static OptionRules[] OptionsOf(Run run, EventRules e, int serial)
    {
        if (!e.Options.Any(o => o.Resource == OptionRules.HandOverResource)) return e.Options;
        var p = State(run).Pending is { } pending && pending.Serial == serial ? pending : throw new InvalidOperationException($"page {e.ID} serial {serial} is not the pending page");
        if ((p.Carrier is { } c ? HandOvers.ForContact(run, c) : null) is not GoodsObjective h) throw new InvalidOperationException($"page {e.ID} needs an open goods hand-over at its contact");
        return [.. e.Options.Select(o => o.Resource == OptionRules.HandOverResource ? o.ForHandOver(h.ResourceType.ToString(), 1, h.Remaining) : o)];
    }

    public static float UnitSize(OptionRules o, PendingEvent p) => EventModel.UnitSize(o.Unit, o.UnitPerTier, o.UnitPerHeat, p.Tier, p.Heat);

    public static Pay PayOf(Run run, OptionRules o, float units, PendingEvent p)
    {
        float size = UnitSize(o, p);
        int whole = EventModel.Whole(units, size);
        return o.Pay switch
        {
            PayKind.None => default,
            PayKind.Money => new Pay(Credits(run, units * size, 0f, p.Tier, p.TechValue), 0, 0, 0, 0),
            PayKind.Tech => new Pay(0, whole, 0, 0, 0),
            PayKind.Crew => new Pay(0, 0, whole, 0, 0),
            PayKind.CrewWork => new Pay(0, 0, 0, whole, 0),
            PayKind.Resource => new Pay(0, 0, 0, 0, whole),
            _ => throw new ArgumentOutOfRangeException(nameof(o), o.Pay, null),
        };
    }

    public static float PointsOf(IEnumerable<OptionPick> picks) => picks.Sum(k => k.Units * k.Rules.Points);

    /// <summary>
    /// The first thing a choice lacks, or null. Any choice: its need and sure cost. A submit also: at least one selected option,
    /// enough points, each selected option's need, and the needs and pays of all selected options on top of the choice's own.
    /// </summary>
    /// <summary>
    /// Spec 2230: a choice that sells a heat cut for money: an outcome cuts heat, and it costs credits (its own cost, or a submit with a
    /// picked option that pays money; forged codes are not a payment). Derived from the rules, so a new event of this kind joins the
    /// shared rule on its own.
    /// </summary>
    public static bool IsPaidHeatCut(ChoiceRules c, IReadOnlyList<OptionPick> picks) =>
        c.Outcomes.Any(o => o.Heat < 0f)
        && (c.Cost is { } cost && (cost.Money > 0f || cost.MoneyPerHeat > 0f) || c.IsSubmit && picks.Any(k => k.Rules.Pay == PayKind.Money));

    public static Unmet? ChoiceUnmet(Run run, ChoiceRules c, PendingEvent p, IReadOnlyList<OptionPick> picks, Snapshot snapshot)
    {
        if (IsPaidHeatCut(c, picks) && !run.HeatBuyOpen()) return new Unmet(UnmetKind.HeatBuy);
        var need = ChoiceNeed(run, c, p);
        if (!c.IsSubmit) return EventModel.FirstUnmet(need, snapshot);
        if (picks.Count == 0) return new Unmet(UnmetKind.Points);
        float needPoints = EventModel.NeedPoints(c.NeedPoints, c.NeedPointsPerHeat, p.Heat);
        if (!EventModel.Enough(PointsOf(picks), needPoints)) return new Unmet(UnmetKind.Points, Amount: needPoints);
        foreach (var pick in picks)
        {
            // An option's own need adds to its pay, like a choice's need adds to its cost: Need Tech 1 with a crate keeps one crate.
            var own = ToNeed(run, pick.Rules.Need, p.Tier, p.TechValue);
            if (EventModel.FirstUnmet(own, snapshot) is { } u) return u;
            var pay = PayOf(run, pick.Rules, pick.Units, p);
            var resources = own.Resources.ToList();
            if (pay.Resource > 0) resources.Add((pick.Rules.Resource, pay.Resource));
            need = EventModel.Plus(need, own.Money + pay.Money, own.Tech + pay.Tech, own.Crew + pay.Crew + pay.CrewWork, resources);
        }
        return EventModel.FirstUnmet(need, snapshot);
    }

    static void PayPick(Run run, SimRoot sim, int playerIndex, OptionPick pick, PendingEvent p, List<string> lines)
    {
        var pay = PayOf(run, pick.Rules, pick.Units, p);
        if (pay.Money > 0) ChangeMoney(run, playerIndex, -pay.Money, lines);
        if (pay.Tech > 0) ChangeTech(sim, -pay.Tech, lines);
        if (pay.Crew > 0) ChangeCrew(sim, -pay.Crew, p.Seed, lines);
        if (pay.Resource > 0) ChangeResource(sim, playerIndex, pick.Rules.Resource, -pay.Resource, lines);
    }

    /// <summary>Salt of an option's risk roll, plus the option index, so each option rolls on its own.</summary>
    const ulong RiskSalt = 0x5249_534B_0000UL;

    /// <summary>An option's effects: per unit (scaled), once, and its risk, rolled from the page seed.</summary>
    static void ApplyPick(Run run, SimRoot sim, int playerIndex, OptionPick pick, PendingEvent p, List<string> lines)
    {
        var o = pick.Rules;
        if (o.Effect is { } fx) ApplyOptionEffect(run, sim, playerIndex, fx.Scaled(pick.Units, p.Tier, all: true), p, lines);
        if (o.Once is { } once) ApplyOptionEffect(run, sim, playerIndex, once, p, lines);
        if (o.Risk is not { } risk) return;
        float chance = EventModel.RiskChance(o.RiskChance, pick.Units);
        float roll = new FastRand(p.Seed, RiskSalt + (ulong)pick.Index).Single();
        Log.Info($"event option {pick.Index + 1} risk roll {roll:0.000} vs {chance:0.000}");
        if (roll < chance) ApplyOptionEffect(run, sim, playerIndex, risk, p, lines);
    }

    static void ApplyOptionEffect(Run run, SimRoot sim, int playerIndex, OutcomeRules fx, PendingEvent p, List<string> lines)
    {
        if (fx.Text.Length > 0) lines.Add(EventText.Fill(fx.Text, run.State.FleetTech, p));
        ApplyOutcome(run, sim, playerIndex, fx, p, lines);
    }

    // ---- Effects. Each effect adds one XML result line.

    static void PayCost(Run run, SimRoot sim, int playerIndex, CostRules? cost, PendingEvent p, List<string> lines)
    {
        if (cost is null) return;
        int money = CostCredits(run, cost, p);
        if (money > 0) ChangeMoney(run, playerIndex, -money, lines);
        int tech = cost.Tech + (cost.OfferUnits ? p.OfferUnits : 0);
        if (tech > 0) ChangeTech(sim, -tech, lines);
        if (cost.Crew > 0) ChangeCrew(sim, -cost.Crew, p.Seed, lines);
        foreach (var r in cost.Resources) ChangeResource(sim, playerIndex, r.ID, -r.At(p.Tier), lines);
    }

    /// <summary>
    /// Spec 1360: C# outcome effects by name, for the outcome field Effect. Areas add theirs in Register, before the events load.
    /// An effect runs in the choice input (sim logic, every machine): run, sim, the chooser, the page, the result lines.
    /// </summary>
    public static readonly Dictionary<string, Action<Run, SimRoot, int, PendingEvent, List<string>>> Effects = new(StringComparer.Ordinal);

    /// <summary>Applies the effects of an outcome and adds one result line per effect. Also used by the Chains area for stage results.</summary>
    /// <param name="heatCutFactor">Spec 2230: the share of a heat cut (negative Heat) that works: the shared factor of a paid heat cut, else 1.</param>
    internal static void ApplyOutcome(Run run, SimRoot sim, int playerIndex, OutcomeRules o, PendingEvent p, List<string> lines, float heatCutFactor = 1f)
    {
        int credits = Credits(run, o.Money, o.MoneyTech, p.Tier, p.TechValue);
        if (credits != 0) ChangeMoney(run, playerIndex, credits, lines);
        if (o.Fame != 0) ChangeFame(run, FameAmount(run, o.Fame, p.Tier), lines);
        if (o.Heat != 0) ChangeHeat(run, sim, o.Heat * run.T.Events.HeatScale * (o.Heat < 0f ? heatCutFactor : 1f), lines);
        if (o.Tech > 0 && o.DropNear.Length > 0) DropNear(sim, playerIndex, o.DropNear, Vaults.TechId, o.Tech, lines);
        else if (o.Tech != 0) ChangeTech(sim, o.Tech, lines);
        if (o.Crew != 0) ChangeCrew(sim, o.Crew, p.Seed, lines);
        if (o.CrewLeaves > 0) ChangeCrew(sim, -o.CrewLeaves, p.Seed, lines, killed: false);
        foreach (var r in o.Resources)
        {
            int amount = r.At(p.Tier);
            if (amount > 0 && o.DropNear.Length > 0) DropNear(sim, playerIndex, o.DropNear, new ID<ResourceRules>(r.ID), amount, lines);
            else ChangeResource(sim, playerIndex, r.ID, amount, lines);
        }
        if (o.HullDamage > 0) DamageHull(sim, o.HullDamage, p.Seed, lines);
        if (o.Reputation != 0) ChangeReputation(run, sim, o.Reputation, p.Tier, lines);
        if (o.BuyerPrice > 0) ChangeBuyerPrice(run, o.BuyerPrice, lines);
        if (o.ClearWanted) ClearWanted(sim, lines);
        if (o.UnlockOffer && ResearchOffers.Unlock(run, p) is { Count: > 0 } techs) lines.Add(EventText.Researched(techs));
        if (o.OfferPrice && p.OfferPrice > 0) ChangeMoney(run, playerIndex, p.OfferPrice, lines);
        foreach (string f in o.SetFlags)
        {
            State(run).Flags.Add(f);
            State(run).FlagSectors[f] = run.State.SectorIndex;
        }
        foreach (string f in o.ClearFlags) State(run).Flags.Remove(f);
        if (o.Spawn.Length > 0) Spawn(run, sim, o.Spawn, p.Seed, playerIndex);
        if (o.HandOver) HandOvers.Deliver(run, p.Carrier, o.HandOverPay, p.PickedUnits);
        if (o.ContactTurns != ContactReaction.None) HandOvers.React(run, sim, p.Carrier, o.ContactTurns);
        if (o.Effect.Length > 0) Effects[o.Effect](run, sim, playerIndex, p, lines);
        // UI only: the chat tells every player the result.
        if (o.Chat && o.Text.Length > 0) Ui.UxKit.ChatLine(run.Game, EventText.Fill(o.Text, run.State.FleetTech, p));
    }

    /// <summary>Gains split between the human players like a mission reward. A loss comes from the chooser and stops at 0.</summary>
    internal static void ChangeMoney(Run run, int playerIndex, int amount, List<string> lines)
    {
        var game = run.Game;
        if (amount > 0)
        {
            int each = amount / game.LogicalHumanPlayerCount;
            foreach (int i in game.HumanPlayersIndexes) game.GetPlayerState(i, deterministic: true).AddMoney(each);
        }
        else
        {
            var state = game.GetPlayerState(playerIndex, deterministic: true);
            amount = -Math.Min(-amount, Math.Max(0, state.Money));
            state.AddMoney(amount);
        }
        if (amount != 0) lines.Add(EventText.Money(amount));
    }

    static void ChangeFame(Run run, int amount, List<string> lines)
    {
        int before = run.Mode.PlayerFame;
        run.Mode.PlayerFame = Math.Max(0, before + amount);
        int delta = run.Mode.PlayerFame - before;
        if (delta != 0) lines.Add(EventText.Fame(delta));
    }

    /// <summary>Reputation with the faction that controls the system. A system without one gets nothing.</summary>
    static void ChangeReputation(Run run, SimRoot sim, float units, int tier, List<string> lines)
    {
        if (sim.MapNode?.ControllingFaction is not { } faction) { lines.Add(EventText.NoFaction()); return; }
        int amount = (int)MathF.Round(units * GameData.StandardMissionReputation(tier));
        if (amount == 0) return;
        run.Mode.AddFactionReputation(faction, amount);
        lines.Add(EventText.Reputation(faction, amount));
    }

    /// <summary>Spec 472: like a paid bounty, every faction stops wanting the players (WantedManager.RemoveFactionFromWanting).</summary>
    static void ClearWanted(SimRoot sim, List<string> lines)
    {
        var wanted = ((Cosmoteer.Modes.Career.CareerSimModeManager)sim.Mode).Wanted;
        var factions = wanted._wantedShips.Keys.ToList();
        foreach (var f in factions) wanted.RemoveFactionFromWanting(f);
        if (factions.Count > 0) lines.Add(EventText.WantedCleared());
        Log.Info($"events: wanted cleared ({factions.Count} factions)");
    }

    static void ChangeBuyerPrice(Run run, float factor, List<string> lines)
    {
        float before = run.State.BuyerPriceMultiplier;
        run.State.BuyerPriceMultiplier = EventModel.BuyerPriceAfter(before, factor);
        lines.Add(EventText.BuyerPrice(run.State.BuyerPriceMultiplier));
        Log.Info($"buyer price multiplier {before:0.00} -> {run.State.BuyerPriceMultiplier:0.00}");
    }

    /// <summary>Spec 922: a gain that the network outage blocks shows "Heat +0 (network down)".</summary>
    internal static void ChangeHeat(Run run, SimRoot sim, float amount, List<string> lines)
    {
        bool blocked = amount > 0 && Run.Hooks.HeatGainsBlocked(run);
        float delta = run.AddHeat(amount, sim);
        if (blocked && amount >= 0.5f) lines.Add(EventText.HeatBlocked());
        else if (Math.Abs(delta) >= 0.5f) lines.Add(EventText.Heat(delta));
    }

    static void ChangeTech(SimRoot sim, int amount, List<string> lines)
    {
        int done = amount > 0 ? Vaults.Add(sim, amount) : -Vaults.Remove(sim, -amount);
        if (done != 0) lines.Add(EventText.Resource(Vaults.TechId, done));
        if (done < amount) lines.Add(EventText.NoVaultRoom(amount - done));
    }

    /// <summary>killed: false removes crew without the death path (no death stats, no casualty), for crew that leave alive.</summary>
    static void ChangeCrew(SimRoot sim, int amount, ulong seed, List<string> lines, bool killed = true)
    {
        var ships = Vaults.HumanShips(sim).OrderBy(sh => sh.Metadata.PlayerIndex).ThenBy(sh => sh.UniqueID).ToList();
        int done = 0;
        if (amount > 0)
        {
            foreach (var ship in ships)
            {
                if (done == amount) break;
                done += ship.Crew.CreateCrewsAtRandomParts(Math.Min(amount - done, Math.Max(0, ship.Crew.RemainingCrewCapacity)));
            }
        }
        else
        {
            // Crew that carry nothing, so no carried tech or cargo vanishes with them.
            var rand = new FastRand(seed, 0x4352_4557UL);
            var pool = ships.SelectMany(sh => sh.Crew.Assigned).Where(c => c.CarriedResource.Quantity == 0).OrderBy(c => c.UniqueID).ToList();
            while (done > amount && pool.Count > 0)
            {
                CrewSoul soul = pool[rand.Int32(0, pool.Count - 1)];
                pool.Remove(soul);
                soul.Delete(killed);
                done--;
            }
        }
        if (done != 0) lines.Add(killed ? EventText.Crew(done) : EventText.CrewLeft(-done));
        if (amount > 0 && done < amount) lines.Add(EventText.NoBunk(amount - done));
    }

    /// <summary>
    /// A cost takes from any player's ships, then from the players' crew who carry it (spec 2382). A gain goes into the human ships,
    /// by player index; spec 2385: the units that do not fit drift loose beside a ship of the player who chose.
    /// </summary>
    static void ChangeResource(SimRoot sim, int playerIndex, string id, int amount, List<string> lines)
    {
        var rid = new ID<ResourceRules>(id);
        int left = Math.Abs(amount);
        if (amount < 0) left -= FleetHold.Take(sim, rid, left);
        else
            foreach (var ship in Vaults.HumanShips(sim).OrderBy(sh => sh.Metadata.PlayerIndex).ThenBy(sh => sh.UniqueID))
            {
                if (left == 0) break;
                left -= ship.Resources.AddResources(rid, left, excludeConstructionSinks: true);
            }
        int done = Math.Sign(amount) * (Math.Abs(amount) - left);
        if (done != 0) lines.Add(EventText.Resource(rid, done));
        if (amount <= 0 || left == 0) return;
        // Spec 1813: with no working player ship there is nowhere to drop them.
        if (SimQueries.AnchorShip(sim, s => s.Metadata.PlayerIndex == playerIndex ? 1f : 0f) is not { } chooser)
        {
            lines.Add(EventText.NoStorage(rid, left));
            return;
        }
        SimQueries.DropLoose(sim, chooser.DetWorldCenter, chooser.WorldBoundingRadius, rid, left);
        lines.Add(EventText.Loose(rid, left));
    }

    /// <summary>
    /// Spec 1141, 2240: a gain drifts loose beside the ship with the tag that is nearest to a ship of the player who chose: live, a wreck
    /// (it keeps its tags), or in stasis. With no such ship in the system (all of it gone), the crates drift beside that player ship, and
    /// the log says so.
    /// </summary>
    static void DropNear(SimRoot sim, int playerIndex, string tagName, ID<ResourceRules> resource, int amount, List<string> lines)
    {
        var tag = new ID<SimObjectSpawner>(tagName);
        // Spec 1813: with no working player ship, the crates drift beside the tagged ship; with neither, there is nowhere to drop them.
        var near = SimQueries.AnchorShip(sim, s => s.Metadata.PlayerIndex == playerIndex ? 1f : 0f)?.DetWorldCenter
            ?? SimQueries.TaggedShips(sim, tag).OrderBy(t => t.Id).Select(t => (Vector2?)t.Location).FirstOrDefault();
        if (near is not { } nearAt)
        {
            Log.Info($"event: {amount} {resource} not dropped: no working player ship and no ship tagged {tagName}");
            return;
        }
        var ship = Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i]).Where(s => s.HasTag(tag))
            .OrderBy(s => s.DetWorldCenter.DistanceSquaredTo(nearAt)).ThenBy(s => s.UniqueID).FirstOrDefault();
        var stasis = ship is null ? SimQueries.TaggedShips(sim, tag).OrderBy(t => t.Location.DistanceSquaredTo(nearAt)).ThenBy(t => t.Id).Select(t => (Vector2?)t.Location).FirstOrDefault() : null;
        // A ship in stasis has no known size; 300 clears most hulls.
        (Vector2 at, float radius) = ship is not null ? (ship.DetWorldCenter, ship.WorldBoundingRadius)
            : stasis is { } loc ? (loc, 300f)
            : (nearAt, 300f);
        if (ship is null && stasis is null) Log.Info($"event: no ship tagged {tagName}; {amount} {resource} drift beside player {playerIndex}'s ship");
        SimQueries.DropLoose(sim, at, radius, resource, amount);
        lines.Add(EventText.Loose(resource, amount));
    }

    /// <summary>Takes fraction × max health from up to 6 random parts of the biggest human ship. Parts keep 1 health; vaults are skipped.</summary>
    static void DamageHull(SimRoot sim, float fraction, ulong seed, List<string> lines)
    {
        var ship = Vaults.HumanShips(sim).OrderByDescending(sh => sh.Parts.Count).ThenBy(sh => sh.UniqueID).FirstOrDefault();
        if (ship is null) return;
        var pool = ship.Parts.Where(pt => pt.Rules.ID != Vaults.VaultId && pt.Health > 1).OrderBy(pt => pt.Location.Y).ThenBy(pt => pt.Location.X).ToList();
        var rand = new FastRand(seed, 0x4855_4C4CUL);
        int hits = Math.Min(6, pool.Count);
        for (int i = 0; i < hits; i++)
        {
            Part part = pool[rand.Int32(0, pool.Count - 1)];
            pool.Remove(part);
            part.Health = Math.Max(1, part.Health - (int)(fraction * part.Rules.MaxHealth));
        }
        if (hits > 0) lines.Add(EventText.HullDamage(hits));
    }

    /// <summary>
    /// Runs a content spawn around a ship of the player who chose (spec 2241), or starts a content mission there (spec 2626).
    /// Existing tags (player_ship and others) are visible to its spawners.
    /// </summary>
    static void Spawn(Run run, SimRoot sim, string name, ulong seed, int playerIndex)
    {
        // Spec 1813: with no working player ship there is nobody to spawn near, so the spawn does not happen.
        if (SimQueries.AnchorShip(sim, s => s.Metadata.PlayerIndex == playerIndex ? 1f : 0f)?.DetWorldCenter is not { } at)
        {
            Log.Info($"event spawn {name} skipped: no working player ship");
            return;
        }
        var rand = new FastRand(seed, 0x5350_4157UL);
        if (EventLibrary.Mission(name) is { } start) start(sim, rand, at);
        else EventLibrary.Spawn(name).Generate(sim, rand, loadInstantly: true, rootLoc: at, addExistingSpawnTags: true);
        Log.Info($"event spawn {name} at {at}");
    }

    /// <summary>
    /// A content or engine error in event logic must not crash the sim tick or an MP input.
    /// It drops the pending page and shows the error. Every client fails the same way, so the sim stays in sync.
    /// </summary>
    static void Guard(Run run, string what, Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            Errors.Report(what, ex.Message, ex);
            State(run).Pending = null;
        }
    }
}
