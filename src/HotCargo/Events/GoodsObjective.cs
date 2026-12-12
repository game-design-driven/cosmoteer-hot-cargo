using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.GalaxyMap;
using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling;
using Halfling.Geometry;
using Halfling.Serialization;
using Halfling.Serialization.Generic;
using HotCargo.Core;

namespace HotCargo.Events;

/// <summary>
/// Spec 2384: a goods delivery. The players gather a common resource (ore, iron, processors) and hand it over to the contact on the shared
/// page <see cref="GoodsPage"/>, in one or more trips (a small hold carries less than MinAmount). The job completes once the units handed
/// over reach MinAmount, at most MaxAmount in all. No lost check and no take-back: the resource is the players' own. Fails when the
/// contact dies.
/// Limit: a vanilla objective, not a content step (spec 2699): the game builds these missions (the Resource Delivery offers in code, and
/// DeliverResources in vanilla rules and in content <c>Steps.Bring</c>, through <see cref="GoodsDelivery"/>), so no content mission holds
/// them. Revisit when the goods deliveries are content missions.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoGoods")]
internal sealed class GoodsObjective : Objective, Missions.IMissionMarkers, IMissionCargo, IHandOver, Missions.ITargetLoss
{
    [Serialize] public ID<ResourceRules> ResourceType { get; private set; }
    [Serialize] public ObjectiveTargetShip ContactShip { get; private set; }
    /// <summary>The fleet holds some of the resource. It follows the fleet.</summary>
    [Serialize(Optional = true)] public bool Held { get; private set; }
    [Serialize] public int MinAmount { get; private set; } = 1;
    [Serialize] public int MaxAmount { get; private set; } = 1;
    /// <summary>Units handed over in earlier trips.</summary>
    [Serialize(Optional = true)] public int Delivered { get; private set; }
    /// <summary>Spec 2384: a POI where the resource is found (vanilla SuggestedCollectionAreaTag). The map marks it while the fleet holds none.</summary>
    [Serialize(Optional = true)] public ObjectID? CollectionDoodadID { get; private set; }
    [Serialize(Optional = true)] public int Tier { get; private set; } = 1;

    /// <summary>The Hail page (mission content) of every goods delivery.</summary>
    internal const string GoodsPage = "deliver_goods";

    /// <summary>Units that one trip can still hand over.</summary>
    internal int Remaining => MaxAmount - Delivered;

    public override string ScriptTypeName => "HotCargoGoods";

    GoodsObjective(ID<ResourceRules> resource, ObjectiveTargetShip contact)
    {
        ResourceType = resource;
        ContactShip = contact ?? throw new ArgumentNullException(nameof(contact));
    }

    [GenericConstructor]
    GoodsObjective(GenericSerialReader reader)
    {
        ContactShip = null!;
        reader.ReflectiveRead(this);
    }

    /// <summary>Spec 2384: a goods delivery of MinAmount to MaxAmount units of the resource to the contact ship of this system.</summary>
    /// <param name="contactAt">Where the contact is: at generation it is not in the sim yet, so the caller gives its place for the tier.</param>
    internal static GoodsObjective New(SimRoot sim, ID<ResourceRules> resource, int minAmount, int maxAmount, ObjectiveTargetShip contact, Vector2 contactAt, ObjectID? collectionPoi)
    {
        if (minAmount < 1 || maxAmount < minAmount) throw new ArgumentOutOfRangeException(nameof(maxAmount), $"goods amount {minAmount} to {maxAmount}: needs 1 <= min <= max");
        return new GoodsObjective(resource, contact)
        {
            MinAmount = minAmount,
            MaxAmount = maxAmount,
            CollectionDoodadID = collectionPoi,
            Tier = Math.Max(1, ((Cosmoteer.Modes.Career.CareerSimModeManager)sim.Mode).TierFields.GetTier(contactAt)),
        };
    }

    /// <summary>The open goods deliveries whose turn came, in mission log order.</summary>
    internal static IEnumerable<GoodsObjective> Open(Run run)
    {
        var found = new List<GoodsObjective>();
        foreach (Mission m in run.Mode.Missions) m.GetObjectives(found);
        // Its turn: a delivery after other steps shows its page only when the sequence reaches it.
        return found.Where(o => o.Completion == CompletionState.InProgress && o._registered);
    }

    public ObjectID Contact => ContactShip.ShipID;
    public string Page => GoodsPage;
    public ID<ResourceRules>? Item => ResourceType;
    public Mission Job => Mission ?? throw new InvalidOperationException("a goods delivery outside a mission");

    /// <summary>A failed delivery lost its contact (spec 1103): a chain stage reads it as "lost".</summary>
    public bool TargetLost => Completion == CompletionState.Failed;

    public IReadOnlyList<ID<ResourceRules>> CargoToTakeBack => [];
    public IEnumerable<ID<ResourceRules>> Items => [ResourceType];
    public IEnumerable<ID<ResourceRules>> GivenOnAccept => [];

    /// <summary>A trip of this many units completes the job: with the earlier trips it reaches MinAmount.</summary>
    internal bool Completes(float units)
    {
        if (units < 1 || units > Remaining) throw new ArgumentOutOfRangeException(nameof(units), units, $"a goods trip takes 1 to {Remaining}");
        return Delivered + units >= MinAmount;
    }

    /// <summary>
    /// Spec 2384: the pay of a goods delivery is linear in the total amount: the job's money reward × total / MaxAmount, so MaxAmount pays
    /// the full reward. Asked for a trip that completes the job.
    /// </summary>
    internal float PayFactor(float units)
    {
        if (!Completes(units)) throw new InvalidOperationException($"a trip of {units} does not complete the goods delivery ({Delivered} of {MinAmount})");
        return (Delivered + units) / MaxAmount;
    }

    /// <summary>Spec 2384: what a completing trip of this many units pays: each money reward of the job × <see cref="PayFactor"/>, rounded like the delivery.</summary>
    internal int Pay(float units) =>
        Job.Rewards.OfType<Cosmoteer.Modes.Career.Missions.Rewards.MoneyReward>()
            .Sum(r => Missions.MissionModel.ScaleReward(r.Money, PayFactor(units), EventModel.HandOverPayRoundTo));

    /// <summary>Spec 2384: a trip that does not reach MinAmount counts and keeps the job open; the completing trip pays for the total.</summary>
    public void Deliver(float payFactor, float units)
    {
        if (!Completes(units))
        {
            Delivered += (int)units;
            Log.Info($"hand-over: goods trip of {units}, {Delivered} of {MinAmount} delivered");
            OnDisplayLinesChanged();
            return;
        }
        float factor = PayFactor(units);
        Delivered += (int)units;
        Log.Info($"hand-over: goods done with {ContactShip.GetPlainTargetName(Job.Game.Sim)}");
        HandOvers.ScalePay(Job, factor);
        Complete();
    }

    public void FailAfterHandOver() => throw new InvalidOperationException("the goods page has no contact reaction");

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        ResourceType.GetIntegrityHash(iHash);
        ContactShip.GetIntegrityHash(iHash);
    }

    public override Range<int>? GetTierRange(SimRoot curSim) => Tier;

    public override MapNode? GetFirstMapNode(GameRoot game) => ContactShip.MapNode;

    /// <summary>Spec 2293: sim state only (the shared map ring reads it in the sim tick): the live contact, else its place.</summary>
    public override Circle? GetAreaLocation(GameRoot game)
    {
        if (Completion != CompletionState.InProgress) return null;
        if (ContactShip.TargetShip is { } ship) return ship.DetWorldBoundingCircle;
        return game.Sim?.MapNode?.UniqueID == ContactShip.MapNodeID && ContactShip.DetLocation() is { } place
            ? new Circle(place, Missions.MissionArea.TunablesFor(game).EscortMarkerRadius) : null;
    }

    /// <summary>Spec 996: the collection area marker goes with the mission.</summary>
    public IEnumerable<ObjectID> MarkerIds => CollectionDoodadID is { } id ? [id] : [];

    public override bool IsPOIAssociated(POIDoodad poi) => Completion == CompletionState.InProgress && poi.UniqueID == CollectionDoodadID && !Held;

    public override bool IsShipAssociated(MetaShip ship) => Completion == CompletionState.InProgress && ContactShip.TargetMetaShip == ship;

    /// <summary>Only a running step expires; an offer stays even when its contact died, and fails at once when accepted (RegisterEvents).</summary>
    public override bool CheckExpired(GameRoot game) => Completion == CompletionState.Failed || _registered && game.Sim is { } sim && ContactGone(sim);

    /// <summary>Gone: not in this system's ships or stasis. By ID, because ObjectiveTargetShip tracks nothing before the step runs.</summary>
    bool ContactGone(SimRoot sim) =>
        sim.NodeId() == ContactShip.MapNodeID && sim.Ships[ContactShip.ShipID] is null && !sim.Stasis.Any(st => st.ReservedObjectID == ContactShip.ShipID);

    public override bool CanFocusDisplayLine(GameRoot game) => Missions.MissionFocus.CanFocus(game, ContactShip);

    public override void OnDisplayLineFocused(GameRoot game) => Missions.MissionFocus.Focus(game, ContactShip);

    /// <summary>The amount to bring, as the texts show it: one number, or the range.</summary>
    string AmountText => MinAmount == MaxAmount ? $"{MinAmount}" : $"{MinAmount} to {MaxAmount}";

    /// <summary>
    /// Spec 2384: the mission text arguments that vanilla DeliverResourcesObjective (with CountableObjective) gives, so that a delivery
    /// offer's title and description ("{resource_type} Procurement") read the same as in vanilla.
    /// </summary>
    public override void GetStringArgs(Dictionary<string, object?> args, GameRoot game)
    {
        base.GetStringArgs(args, game);
        args["to_ship"] = ContactShip.GetXmlTargetName(game.Sim);
        var r = ResourceType.GetResourceRules();
        args["resource_type"] = r.NameKey;
        args["resource_type_plural"] = r.GetPluralNameKey();
        args["resource_icon"] = r.TextIconXml;
        args["target_count"] = AmountText;
    }

    public override void GetDisplayLinesImpl(List<DisplayLine> lines, GameRoot game, CompletionState parentState)
    {
        var r = ResourceType.GetResourceRules();
        lines.Add(new DisplayLine
        {
            Text = Strings.KeyStringFmt(Delivered > 0 ? "HotCargoEventMissions/GoodsPartFmt" : "HotCargoEventMissions/GoodsFmt",
                AmountText, r.TextIconXml, r.NameKey, ContactShip.GetXmlTargetName(game.Sim), Delivered),
            State = Completion,
            CanFocus = CanFocusDisplayLine,
            OnFocused = OnDisplayLineFocused,
        });
        if (Completion == CompletionState.InProgress && _lineBlock is { } why)
            lines.Add(new DisplayLine { Text = new Halfling.Gui.Components.Text.SimpleTextProvider(Halfling.StringTools.EscapeForXml(why), null), State = CompletionState.InProgress });
    }

    /// <summary>Why the contact's comms do not show this delivery's line, as of the last tick, or null (spec 2382).</summary>
    string? _lineBlock;

    /// <summary>
    /// True while the mission runs this step. A Sequential parent registers a step only when it reaches it, on every machine,
    /// so this is the same everywhere. Vanilla IsActive does not follow the sequence.
    /// </summary>
    bool _registered;

    EventHandler<SimRoot>? _tick;
    EventHandler<EventArgs>? _contactKilled;

    public override void RegisterEvents(GameRoot game, bool isLoading)
    {
        _registered = true;
        ContactShip.Killed += _contactKilled ??= Errors.Guarded<EventArgs>("goods contact killed", OnContactKilled);
        game.EventHub.Tick += _tick ??= Errors.Guarded<SimRoot>("goods tick", OnTick);
        if (!isLoading && game.Sim is { } sim && ContactGone(sim)) OnContactKilled(null, EventArgs.Empty);
    }

    public override void UnregisterEvents(GameRoot game)
    {
        _registered = false;
        ContactShip.Killed -= _contactKilled;
        game.EventHub.Tick -= _tick;
    }

    void OnContactKilled(object? sender, EventArgs e)
    {
        if (Completion == CompletionState.InProgress) Fail();
    }

    void OnTick(object? sender, SimRoot sim)
    {
        if (Mission?.Game is not { } game || Completion != CompletionState.InProgress || sim != game.Sim) return;
        if (Run.Current is { } run && run.Game == game && (Held ? HandOvers.LineBlock(run, sim, Contact) : null) is var block && block != _lineBlock)
        {
            _lineBlock = block;
            Log.Info($"hand-over: goods line {(block is null ? "shows" : $"blocked: {block}")}");
            OnDisplayLinesChanged();
        }
        // During a jump the ships are in limbo: no human ship is in any system, so the fleet holds 0 units.
        if (!FleetHold.FleetHere(sim)) return;
        bool enough = HandOvers.FleetUnits(sim, HandOvers.Forms(ResourceType)) >= 1;
        if (enough == Held) return;
        Held = enough;
        OnDisplayLinesChanged();
    }

    public override int GetTypeIntegrityHash() => 0x4843_4744; // "HCGD"
}
