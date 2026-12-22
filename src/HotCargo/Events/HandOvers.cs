using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Cosmoteer.Localization;
using HotCargo.Core;

namespace HotCargo.Events;

/// <summary>
/// An objective whose item leaves the players' ships with the mission (spec 1101, 1144). When the mission leaves the log,
/// <see cref="MissionCargo"/> takes one unit back: the first of these forms that a player ship holds.
/// </summary>
internal interface IMissionCargo
{
    /// <summary>The forms of the unit to take back, or empty when none is due.</summary>
    IReadOnlyList<ID<ResourceRules>> CargoToTakeBack { get; }
    /// <summary>Spec 1330: the items of the mission's hand-overs, given on accept or not. Scavengers and thieves leave them alone.</summary>
    IEnumerable<ID<ResourceRules>> Items { get; }
    /// <summary>Spec 1101: the items that the accept loads into a ship of the accepting player.</summary>
    IEnumerable<ID<ResourceRules>> GivenOnAccept { get; }
}

/// <summary>
/// Spec 1102: an open exchange in the comms of a contact ship: a goods delivery (<see cref="GoodsObjective"/>) or a content hand-over step
/// (Content.HandOverRun). Its page shows in the contact's comms; an outcome with HandOver = true calls <see cref="Deliver"/>.
/// </summary>
internal interface IHandOver
{
    ObjectID Contact { get; }
    /// <summary>The ID of the Hail page (HailTarget = Contact) that the contact shows.</summary>
    string Page { get; }
    /// <summary>The item that the page takes, or null when the page alone says what changes hands.</summary>
    ID<ResourceRules>? Item { get; }
    /// <summary>The mission whose money rewards the exchange scales (spec 1118, 2384).</summary>
    Mission Job { get; }
    /// <summary>The page outcome with HandOver = true. The page cost already took the item. Sim logic.</summary>
    void Deliver(float payFactor, float units);
    /// <summary>Spec 1118: the contact took the item and ended the deal. The job fails, and the players hold nothing for it. Sim logic.</summary>
    void FailAfterHandOver();
}

/// <summary>The open exchanges at contacts, and the rules that goods deliveries and content hand-overs share (spec 1102, 1103, 1117, 2383).</summary>
internal static class HandOvers
{
    /// <summary>The open exchanges, in mission log order: goods deliveries, then content hand-over steps.</summary>
    public static IEnumerable<IHandOver> Open(Run run) => GoodsObjective.Open(run).Concat(Content.HandOverRun.Open(run));

    /// <summary>The open exchange whose contact is this ship, or null.</summary>
    public static IHandOver? ForContact(Run run, ObjectID shipId) => Open(run).FirstOrDefault(h => h.Contact == shipId);

    static IHandOver Require(Run run, ObjectID? contact) =>
        contact is { } id && ForContact(run, id) is { } h ? h
            : throw new InvalidOperationException($"a hand-over outcome ran on ship {contact?.ToString() ?? "none"}, which is no open hand-over contact");

    /// <summary>The page outcome of a hand-over (HandOver = true) on this contact. Sim logic.</summary>
    /// <paramref name="payFactor"/> above 0 scales the job's money reward (spec 1118: the contact notices and pays less).
    public static void Deliver(Run run, ObjectID? contact, float payFactor = 0f, float units = 0f) => Require(run, contact).Deliver(payFactor, units);

    /// <summary>Scales each money reward of the job (spec 1118, 2384). Sim logic.</summary>
    internal static void ScalePay(Mission job, float payFactor)
    {
        foreach (var reward in job.Rewards.OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>())
        {
            int before = reward.Money;
            reward.Money = Missions.MissionModel.ScaleReward(reward.Money, payFactor, EventModel.HandOverPayRoundTo);
            Log.Info($"hand-over: pay {before} x {payFactor} = {reward.Money}");
        }
    }

    /// <summary>
    /// Spec 1118: the contact took the item and ends the deal. The job fails. Hostile: the contact gets its own hostile allegiance and
    /// hunts the players. Leaves: it jumps out of the system. Sim logic.
    /// </summary>
    public static void React(Run run, SimRoot sim, ObjectID? contact, ContactReaction reaction)
    {
        var h = Require(run, contact);
        var ship = sim.Ships[h.Contact] ?? throw new InvalidOperationException("the contact is not live");
        Log.Info($"hand-over: {ship.Metadata.PlainShipName} reacts with {reaction}; the job fails");
        h.FailAfterHandOver();
        switch (reaction)
        {
            case ContactReaction.Hostile:
                var career = (Cosmoteer.Modes.Career.CareerSimModeManager)sim.Mode;
                ship.Metadata.PlayerIndex = career.AllocUniquePlayerIndex();
                if (ship.AI is { Parameters: { } parameters } ai)
                {
                    // The courier contact keeps to its spot (acquire range 200); a hostile contact hunts across the area.
                    var p = parameters.Clone();
                    p.PatrolOrigin = ship.DetWorldCenter;
                    p.TargetAcquireRangeFromOrigin = 4000f;
                    p.TargetUnacquireRangeFromOrigin = 6000f;
                    ai.Parameters = p;
                }
                break;
            case ContactReaction.Leaves:
                // The diplomacy area's leaving list plays the FTL jump-out and removes the ship (spec 195).
                run.State.Diplomacy.Leaving.Add(new Diplomacy.Leaving { Ship = ship.UniqueID, Due = run.State.GameSeconds + 2 });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(reaction), reaction, "no reaction");
        }
    }

    /// <summary>
    /// The item and the items that its actions turn it into (spec 1117). An Opened Case is still the job's case: it counts as held, and
    /// the hand-over page takes it.
    /// </summary>
    public static ID<ResourceRules>[] Forms(ID<ResourceRules> item) =>
        [item, .. ItemActions.For(item).Where(a => a.Becomes is not null).Select(a => a.Becomes!.Value).Distinct()];

    public static int FleetUnits(SimRoot sim, ID<ResourceRules>[] forms) => forms.Sum(f => FleetHold.Units(sim, f));
    public static int UnitsLeft(SimRoot sim, ID<ResourceRules>[] forms) => forms.Sum(f => FleetHold.Left(sim, f));

    /// <summary>Spec 2381: loose units of the item in this sim (a source broke and spilled it), lowest ID first.</summary>
    internal static IEnumerable<Nugget> LooseUnits(SimRoot sim, ID<ResourceRules> item)
    {
        var forms = Forms(item);
        return sim.Nuggets.Where(n => forms.Contains(n.ResourceType)).OrderBy(n => n.UniqueID);
    }

    /// <summary>
    /// Spec 2382, 2383: why the contact's comms do not show the exchange's line now, or null when they show it. The line shows over a
    /// waiting page (it parks that page), but only one page parks at a time: while another page is open with a page parked behind it, the
    /// line waits. It also waits while a player has the waiting page's ship open in comms (spec S22-1). A page in the contact's own comms shows there, so it is no block. Sim state only.
    /// </summary>
    internal static string? LineBlock(Run run, SimRoot sim, ObjectID contact)
    {
        if (run.State.Events.Pending is not { } p || p.Carrier == contact || EventRunner.Room(run, sim).ForHandOver) return null;
        string title = EventLibrary.Get(p.EventId).Title;
        string? carrier = p.Carrier is { } c ? sim.Ships[c]?.Metadata.PlainShipName ?? sim.Stasis[c]?.ObjectName : null;
        return carrier is null
            ? Strings.FormatText("HotCargoEventMissions/HandOverWaitFmt", title)
            : Strings.FormatText("HotCargoEventMissions/HandOverWaitAtFmt", title, carrier);
    }
}

/// <summary>
/// Items that a mission gives on accept (spec 1101): one unit of each item that a hand-over of the mission gives goes to the accepting
/// player's ship with room. The contracts accept gate refuses the accept when no ship has room. A job that leaves the log without its
/// hand-over takes its unit back.
/// </summary>
public static class MissionCargo
{
    static List<IMissionCargo> Of(Mission m)
    {
        var found = new List<Cosmoteer.Modes.Career.Missions.Objectives.Objective>();
        m.GetObjectives(found, o => o is IMissionCargo);
        return [.. found.Cast<IMissionCargo>()];
    }

    static IEnumerable<ID<ResourceRules>> Given(Mission m) => Of(m).SelectMany(o => o.GivenOnAccept);

    /// <summary>The items of every hand-over of the mission, given on accept or not. Scavengers leave them alone (spec 1330).</summary>
    public static IEnumerable<ID<ResourceRules>> ItemTypes(Mission m) => Of(m).SelectMany(o => o.Items);

    /// <summary>The first ship of this player, by ID, that can take one unit. Deterministic order.</summary>
    static Ship? ShipWithRoom(SimRoot sim, int playerIndex, ID<ResourceRules> resource) =>
        Tech.Vaults.HumanShips(sim).Where(s => s.Metadata.PlayerIndex == playerIndex)
            .OrderBy(s => s.UniqueID)
            .FirstOrDefault(s => s.Resources.GetBestReceivingSink(resource, 1, MPValueType.Confirmed, out _, includeAnticipatedDeliveries: false, externalDelivery: false,
                excludeDeconstructionQueued: false, ignoreAllowManualReceiveToggles: true, excludeConstructionSinks: true) is not null);

    /// <summary>The first item that no ship of this player has room for, or null when all fit.</summary>
    public static ID<ResourceRules>? NoRoomFor(SimRoot sim, Mission m, int playerIndex) =>
        Given(m).Select(r => (ID<ResourceRules>?)r).FirstOrDefault(r => ShipWithRoom(sim, playerIndex, r!.Value) is null);

    /// <summary>
    /// Runs inside the accept input after the mission reached the log. Sim logic. The hand-over step counts the item as held from its
    /// start (Content.HandOverRun), so nothing here marks it.
    /// </summary>
    public static void Load(SimRoot sim, Mission m, int playerIndex)
    {
        foreach (var r in Given(m))
        {
            var ship = ShipWithRoom(sim, playerIndex, r) ?? throw new InvalidOperationException($"no room for {r} after the accept check");
            if (ship.Resources.AddResources(r, 1, excludeConstructionSinks: true) != 1) throw new InvalidOperationException($"{ship.Metadata.PlainShipName} did not take {r}");
            Log.Info($"mission cargo: {r} loaded into {ship.Metadata.PlainShipName} for {m.MetatypeID} {m.MissionID}");
        }
        Watch(m.Game);
    }

    /// <summary>Takes one unit of the item back from the fleet: the first form that a ship holds, sealed or opened (spec 1117). Sim logic.</summary>
    internal static void TakeBack(SimRoot sim, IReadOnlyList<ID<ResourceRules>> forms, string why)
    {
        int removed = forms.Select(f => FleetHold.Take(sim, f, 1)).FirstOrDefault(n => n > 0);
        Log.Info($"mission cargo: {why}; took back {removed} {forms[0]}");
    }

    /// <summary>Sim tick (Run.Hooks): watches the mission log of the current game.</summary>
    internal static void OnTick(Run run, SimRoot sim, double dt) => Errors.Guard("mission cargo tick", () =>
    {
        if (sim == run.Game.Sim) Watch(run.Game);
    });

    static MissionList? _watched; // static-state: current run MissionList subscription, reattached on GameStarted

    internal static void OnGameStarted(Run run) => Watch(run.Game);

    /// <summary>Subscribes to the mission log of the current game. A new or loaded game has a new log.</summary>
    internal static void Watch(GameRoot game)
    {
        if (Run.Current is not { } run || run.Game != game || _watched == run.Mode.Missions) return;
        if (_watched is not null) _watched.MissionRemoved -= _missionRemoved;
        _watched = run.Mode.Missions;
        _watched.MissionRemoved += _missionRemoved ??= Errors.Guarded<Mission>("mission cargo", OnMissionRemoved);
    }

    /// <summary>A job without its hand-over (failed or abandoned) takes its unit back, so dead cargo does not block a storage slot.</summary>
    static EventHandler<Mission>? _missionRemoved;

    static void OnMissionRemoved(object? sender, Mission m)
    {
        if (Run.Current is not { } run || !ReferenceEquals(sender, run.Mode.Missions) || run.Game.Sim is not { } sim) return;
        foreach (var forms in Of(m).Select(o => o.CargoToTakeBack).Where(f => f.Count > 0))
            TakeBack(sim, forms, $"{m.MetatypeID} {m.MissionID} left the log");
    }
}
