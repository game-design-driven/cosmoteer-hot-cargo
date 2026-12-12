using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling.Geometry;
using Halfling.Gui.Components.Text;
using Halfling.Serialization;
using HotCargo.Core;
using HotCargo.Events;
using HotCargo.Missions;
using VanillaMission = Cosmoteer.Modes.Career.Missions.Mission;

namespace HotCargo.Content;

/// <summary>
/// Spec 1100 to 1107, 1117, 1118, 2380 to 2383, 2632: the runtime of <see cref="HandOverStep"/>, an exchange with the contact ship.
/// With an item, the contact's comms page takes one unit (<see cref="HandOvers.Deliver"/>). The accept gives it (GiveOnAccept), or the
/// players recover it first: the line reads "Recover" until the fleet holds it. Once held, the step fails when no unit is left in the
/// players' ships or loose in the system. Without an item, the page alone says what changes hands. With a ship, the contact takes that
/// ship when it arrives with no player crew aboard. The step fails when the contact dies or the ship is gone.
/// Limit: the lost check counts units of the item, not units of this mission. Two open jobs with the same item fail only when every
/// unit is gone. Sundive also gives a Flight Recorder (spec 1144), so a Black Box hand-over can take a Sundive recorder while both run.
/// Revisit if players report it.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoHandOverStep")]
internal sealed class HandOverRun : StepRun<HandOverStep>
{
    /// <summary>The fleet held the item at least once (the accept loaded it, or the players recovered it). The lost check starts here.</summary>
    [Serialize(Optional = true)] public bool Held { get; private set; }
    /// <summary>Spec 2381: the source ship's name when the step started, for the line. Null without a source, or when it was gone then.</summary>
    [Serialize(Optional = true)] public string? SourceName { get; private set; }

    static ID<ResourceRules>? ItemOf(StepContext c) => Def(c).Item is { } item ? new ID<ResourceRules>(item.Value) : null;

    static ObjectiveTargetShip Contact(StepContext c) => MeetRun.ShipOf(c, Def(c).Contact);

    static ObjectiveTargetShip? Source(StepContext c) => Def(c).Source is { } source ? MeetRun.ShipOf(c, source) : null;

    /// <summary>The hull of the ship to deliver: a wreck that the players claimed keeps it (ObjectiveTargetShip loses it).</summary>
    static ObjectID? Delivered(StepContext c) =>
        Def(c).Ship is { } ship ? c.Mission.HullOf(ship) ?? throw new InvalidOperationException($"{c.Step.Name}: the spawn {ship.Name} has no ship") : null;

    /// <summary>Spec 2381: the line reads "Recover": the players must still get the item out of the source ship.</summary>
    internal bool Recovering(StepContext c) => !Held && Def(c).Source is not null;

    internal override void Start(StepContext c)
    {
        // Spec 1101: the accept loaded the item (MissionCargo.Load).
        Held = Def(c).GiveOnAccept;
        if (Source(c) is { } source) SourceName = c.Sim.Ships[source.ShipID]?.Metadata.PlainShipName ?? c.Sim.Stasis[source.ShipID]?.ObjectName;
        Log.Info($"hand-over: step {c.Step.Name} starts (held: {Held})");
    }

    internal override Vector2? Tick(StepContext c)
    {
        if (Def(c).Gone(c.Mission, c.Game) is { } why)
        {
            Log.Info($"hand-over: step {c.Step.Name} fails ({why})");
            c.Mission.Fail(c.Game, why, null, targetLost: true);
            return null;
        }
        if (Delivered(c) is { } delivered)
            return c.Sim.Ships[delivered] is { } ship ? DeliverShip(c, ship) : null;
        ItemTick(c);
        if (Recovering(c)) RecoverMarkers.Mark(c, this);
        return null;
    }

    /// <summary>The item check runs in every system: the players can lose the item away from the contact (spec 1103).</summary>
    internal override void Away(StepContext c) => ItemTick(c);

    /// <summary>Spec 1103, 1107: the fleet takes hold of the item, or loses it.</summary>
    void ItemTick(StepContext c)
    {
        // During a jump the ships are in limbo: no human ship is in any system, so the fleet holds 0 units. Not a loss (spec 1103).
        if (ItemOf(c) is not { } item || !FleetHold.FleetHere(c.Sim)) return;
        var forms = HandOvers.Forms(item);
        if (!Held)
        {
            if (HandOvers.FleetUnits(c.Sim, forms) > 0)
            {
                Held = true;
                Log.Info($"hand-over: the fleet recovered {item}");
                c.Track.Changed();
                return;
            }
            // The source is gone (destroyed, or salvaged with the unit destroyed) and no unit drifts loose: it is lost.
            if (SourceGone(c) && HandOvers.UnitsLeft(c.Sim, forms) == 0) Lose(c, item, "the source is gone and no unit is loose");
            return;
        }
        if (HandOvers.UnitsLeft(c.Sim, forms) == 0) Lose(c, item, "no unit is left in the fleet or the system");
    }

    bool SourceGone(StepContext c) => c.Here && Source(c) is { } source && c.Sim.Ships[source.ShipID] is null && c.Sim.Stasis[source.ShipID] is null;

    static void Lose(StepContext c, ID<ResourceRules> item, string why)
    {
        Log.Info($"hand-over: {why}; the job fails");
        // Fail can take the mission out of the log at once, so read everything first.
        string name = item.GetResourceRules().NameKey.Text;
        c.Mission.Fail(c.Game, "item_lost", null, targetLost: true);
        // UI only: tell the players why.
        Ui.UxKit.CenterText(c.Game, Strings.FormatText("HotCargoEventMissions/HandOverLostFmt", name));
    }

    /// <summary>Spec 2380, 1877: the contact takes the ship once it arrived with no player crew aboard. A surrendered ship flies there.</summary>
    Vector2? DeliverShip(StepContext c, Ship ship)
    {
        var contact = Contact(c);
        SteerSurrendered(c, ship, contact);
        if (!Arrived(c, ship, contact) || PlayerCrewAboard(c.Sim, ship)) return null;
        Log.Info($"hand-over: {contact.GetPlainTargetName(c.Sim)} takes {ship.Metadata.PlainShipName}");
        var at = ship.DetWorldCenter;
        c.Sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
        return at;
    }

    static bool Arrived(StepContext c, Ship ship, ObjectiveTargetShip contact) =>
        contact.TargetShip is { } live && Escorts.ShipDelivery.Arrived(c.Game, ship.DetWorldBoundingCircle, live.DetWorldBoundingCircle);

    /// <summary>Human crew whose home is the ship, or who stand on it now.</summary>
    static bool PlayerCrewAboard(SimRoot sim, Ship ship) =>
        (sim.Mode.IsHumanPlayerShip(ship) && ship.Crew.Assigned.Count > 0)
        || Tech.Vaults.HumanShips(sim).SelectMany(s => s.Crew.Assigned).Any(crew => crew.CurrentShip == ship);

    /// <summary>A surrendered ship to deliver stays in the system and flies to the contact (spec 2380).</summary>
    static void SteerSurrendered(StepContext c, Ship ship, ObjectiveTargetShip contact)
    {
        if (contact.DetLocation() is not { } at || !((CareerSimModeManager)c.Sim.Mode).SurrenderedAIs.Contains(ship.UniqueID)) return;
        if (ship.AI is not { Parameters: { } parameters } ai || parameters.PatrolOrigin is { } origin && origin.DistanceTo(at) < 100f) return;
        var p = parameters.Clone();
        p.PatrolOrigin = at;
        ai.Parameters = p;
        Log.Info($"hand-over: surrendered {ship.Metadata.PlainShipName} flies to its contact");
    }

    /// <summary>Spec 2380: why the ship that arrived still waits (player crew aboard: the contact takes the ship), or null.</summary>
    static string? ShipWait(StepContext c) =>
        Delivered(c) is { } delivered && c.Sim.Ships[delivered] is { } ship && Arrived(c, ship, Contact(c)) && PlayerCrewAboard(c.Sim, ship)
            ? Strings.FormatText("HotCargoEventMissions/DeliverCrewFmt", ship.Metadata.PlainShipName)
            : null;

    /// <summary>Spec 2380, 2383: why the step waits: crew aboard the ship to deliver, or another hand-over page that holds a parked page.</summary>
    internal string? Block(StepContext c)
    {
        if (!c.Here) return null;
        if (ShipWait(c) is { } wait) return wait;
        // Spec 2383: the step still reads "Recover", so its line does not show yet.
        if (Def(c).Page is null || ItemOf(c) is not null && !Held || Run.Current is not { } run || run.Game != c.Game) return null;
        return HandOvers.LineBlock(run, c.Sim, Contact(c).ShipID);
    }

    /// <summary>The page outcome with HandOver = true. The pay factor above 0 scales the job's money reward (spec 1118). Sim logic.</summary>
    void Deliver(StepContext c, float payFactor)
    {
        var contact = Contact(c);
        Log.Info($"hand-over: step {c.Step.Name} done with {contact.GetPlainTargetName(c.Sim)}");
        if (payFactor > 0f) HandOvers.ScalePay(Job(c), payFactor);
        c.Mission.StepDone(c, contact.DetLocation() ?? c.Mission.SpawnOf(Def(c).Contact).Location);
    }

    static VanillaMission Job(StepContext c) => c.Mission.Mission ?? throw new InvalidOperationException($"{c.Step.Name}: a hand-over outside a mission");

    /// <summary>Spec 1101: a job that fails while the fleet holds its item takes one unit back (the mission leaves the log at once).</summary>
    internal override void End(StepContext c, StepEnd why)
    {
        base.End(c, why);
        if (why == StepEnd.Failed && Held && ItemOf(c) is { } item) MissionCargo.TakeBack(c.Sim, HandOvers.Forms(item), $"{c.Mission.Content} failed");
    }

    internal override void Lines(StepContext c, List<Objective.DisplayLine> lines)
    {
        // A runtime that does not run the step (the offer's line, or the line after the step ended) names the exchange: "Hand over".
        bool running = c.Track.Run == this;
        if (c.Def.LineText is not null || ItemOf(c) is not { } item) base.Lines(c, lines);
        else lines.Add(new Objective.DisplayLine { Text = new Ui.LiveText(() => ItemLine(c, item, Held || !running)), State = CompletionState.InProgress });
        if (running && Block(c) is { } why)
            lines.Add(new Objective.DisplayLine { Text = new SimpleTextProvider(Halfling.StringTools.EscapeForXml(why), null), State = CompletionState.InProgress });
    }

    /// <summary>Spec 1107, 2381: "Hand over" once the fleet holds the item, else "Recover", with the source ship's name.</summary>
    string ItemLine(StepContext c, ID<ResourceRules> item, bool held)
    {
        var r = item.GetResourceRules();
        if (held) return Strings.FormatText("HotCargoEventMissions/HandOverFmt", r.TextIconXml, r.NameKey.Text, Contact(c).GetXmlTargetName(c.Game.Sim));
        return SourceName is { } from
            ? Strings.FormatText("HotCargoEventMissions/RecoverFromFmt", r.TextIconXml, r.NameKey.Text, Halfling.StringTools.EscapeForXml(from))
            : Strings.FormatText("HotCargoEventMissions/RecoverFmt", r.TextIconXml, r.NameKey.Text);
    }

    /// <summary>The source ship when it is live in this sim, else null.</summary>
    internal Ship? LiveSource(StepContext c) => c.Here && Source(c) is { } source ? c.Sim.Ships[source.ShipID] : null;

    /// <summary>Spec 2381: where the item to recover is: a loose unit first (the players must pick it up), else the source ship, live or in stasis.</summary>
    internal FocusTarget RecoverWhere(StepContext c)
    {
        var source = Source(c) ?? throw new InvalidOperationException($"{c.Step.Name}: a hand-over without a source has nothing to recover");
        if (!c.Here) return new(c.Mission.NodeId, null, null, null);
        if (ItemOf(c) is { } item && HandOvers.LooseUnits(c.Sim, item).FirstOrDefault() is { } loose) return new(c.Mission.NodeId, null, null, loose.DetWorldLocation);
        var live = LiveSource(c);
        return new(c.Mission.NodeId, live, null, live?.DetWorldCenter ?? c.Sim.Stasis[source.ShipID]?.Location);
    }

    ObjectID? AreaMarker(StepContext c) => Def(c).Area is { } area ? c.Mission.SpawnOf(area).Markers.Select(id => (ObjectID?)id).FirstOrDefault() : null;

    /// <summary>Where the players go now: the item to recover, else the contact (live, else its area, else its place).</summary>
    internal override Circle? Area(StepContext c)
    {
        // Spec 2381: the item to recover. Radius 0 for a point, as vanilla MetaShip gives a ship in stasis.
        if (Recovering(c))
            return RecoverWhere(c) switch
            {
                { Live: { } source } => source.DetWorldBoundingCircle,
                { Location: { } at } => new Circle(at, 0f),
                _ => null,
            };
        // Spec 2293: the live contact, else its area, also before the players explore it, else its place. Playtest 2026-11-30: a courier
        // contact far away showed nothing on the map.
        var contact = Contact(c);
        if (contact.TargetShip is { } ship) return ship.DetWorldBoundingCircle;
        if (AreaMarker(c) is { } id && c.Sim.Doodads[id] is POIDoodad poi) return new Circle(poi.WorldLocation, poi.WorldUniformScale);
        return contact.DetLocation() is { } place ? new Circle(place, MissionArea.TunablesFor(c.Game).EscortMarkerRadius) : null;
    }

    /// <summary>Spec 2292, 2381: the click shows the item to recover while the line reads "Recover", else the contact or its area.</summary>
    internal override FocusTarget? Focus(StepContext c)
    {
        if (Recovering(c)) return RecoverWhere(c);
        var contact = Contact(c);
        return new(c.Mission.NodeId, contact.TargetShip, AreaMarker(c), contact.DetLocation());
    }

    /// <summary>The source while the line reads "Recover", else the contact (the map and telemetry).</summary>
    internal override ObjectiveTargetShip? StepShip(StepContext c) => Recovering(c) ? Source(c) : Contact(c);

    internal override IEnumerable<ResourceId> Cargo(StepContext c) =>
        Held && ItemOf(c) is { } item ? HandOvers.Forms(item).Select(f => new ResourceId(f.ToString())) : [];

    /// <summary>Tests (ms_step): the contact takes the ship, or the page's hand-over outcome runs. Single player.</summary>
    internal override void Finish(StepContext c)
    {
        if (Delivered(c) is { } delivered)
        {
            // The ship to deliver can be in stasis when the players flew to the contact first; the test delivers it from there too.
            if (c.Sim.Ships[delivered] is { } ship) c.Sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
            else if (c.Sim.Stasis.FirstOrDefault(s => s.ReservedObjectID == delivered) is { } stasis) c.Sim.Stasis.RemoveStasisSpawner(stasis);
            else throw new InvalidOperationException($"{c.Step.Name}: the ship to deliver is gone");
            c.Mission.StepDone(c, Contact(c).DetLocation() ?? c.Mission.SpawnOf(Def(c).Contact).Location);
            return;
        }
        Deliver(c, 0f);
    }

    /// <summary>Tests: "held" (the fleet held the item), "recovering" (the line reads "Recover"), "blocked" (a wait line shows).</summary>
    internal override double? Measure(StepContext c, string name) => name switch
    {
        "held" => Held ? 1 : 0,
        "recovering" => Recovering(c) ? 1 : 0,
        "blocked" => Block(c) is null ? 0 : 1,
        _ => null,
    };

    /// <summary>The running hand-over steps of the run, in mission log order, each with its context.</summary>
    internal static IEnumerable<(HandOverRun Run, StepContext Context)> Running(Run run) =>
        ContentObjective.RunningSteps(run.Mode, run.Game).Where(x => x.Run is HandOverRun).Select(x => ((HandOverRun)x.Run, x.Context));

    /// <summary>Spec 1102: the running hand-overs with a page: their contacts' comms show it.</summary>
    internal static IEnumerable<IHandOver> Open(Run run) =>
        Running(run).Where(x => Def(x.Context).Page is not null).Select(x => (IHandOver)new Exchange(x.Run, x.Context));

    /// <summary>
    /// Spec 2380: the ship to deliver of a hand-over that has not ended, also before its turn (a ship that surrenders in the step before
    /// must not jump out). Vanilla must not fly it out of the system.
    /// </summary>
    internal static bool IsHeld(Run run, ObjectID shipId)
    {
        var found = new List<ContentObjective>();
        foreach (VanillaMission m in run.Mode.Missions) m.GetObjectives(found);
        return found.Where(o => o.Completion == CompletionState.InProgress && o.Plan is not null).Any(o =>
            o.StepsAhead(o.Plan!).Any(s => s.Required is HandOverStep { Ship: { } ship } && o.HullOf(ship) == shipId));
    }

    /// <summary>A running hand-over as the comms pages see it.</summary>
    sealed class Exchange(HandOverRun run, StepContext c) : IHandOver
    {
        public ObjectID Contact => HandOverRun.Contact(c).ShipID;
        public string Page => c.Mission.Plan?.PageId(Def(c).Page ?? throw new InvalidOperationException($"{c.Step.Name}: the hand-over has no page"))
            ?? throw new InvalidOperationException($"{c.Mission.Content}: the content is gone or changed");
        public ID<ResourceRules>? Item => ItemOf(c);
        public VanillaMission Job => HandOverRun.Job(c);
        public void Deliver(float payFactor, float units) => run.Deliver(c, payFactor);

        public void FailAfterHandOver()
        {
            run.Held = false;
            c.Mission.Fail(c.Game, "contact_turned", null, targetLost: true);
        }
    }
}

/// <summary>Spec 2380: a surrendered ship that a hand-over must deliver does not leave the system until the mission ends.</summary>
[HarmonyLib.HarmonyPatch(typeof(Cosmoteer.Ships.AI.StrategyModules.AIExitSectorModule), nameof(Cosmoteer.Ships.AI.StrategyModules.AIExitSectorModule.OnAITick))]
static class HeldShipExitPatch
{
    static bool Prefix(Cosmoteer.Ships.AI.StrategyModules.AIExitSectorModule __instance, Ship ship, ref bool __result)
    {
        // Cheap check first: this runs on every AI tick of every ship with the module.
        if (!__instance.IsActivated) return true;
        bool held = false;
        Errors.Guard("held ship exit", () => held = Run.Current is { } run && ship.Sim == run.Game.Sim && HandOverRun.IsHeld(run, ship.UniqueID));
        if (!held) return true;
        __result = false;
        return false;
    }
}
