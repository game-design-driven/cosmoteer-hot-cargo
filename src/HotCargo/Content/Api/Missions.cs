namespace HotCargo.Content;

/// <summary>Spec 2625: a mission.</summary>
public sealed class Mission : Handle<MissionDef>
{
    internal override string Kind => "mission";
}

/// <summary>Spec 2625: what a mission is. Steps run in order; the last step that pays is <see cref="Steps.CollectPay"/>.</summary>
public sealed record MissionDef
{
    public required Offer Offer { get; init; }
    /// <summary>The name in the offer list and the log. Short: at most 40 characters (spec 2662).</summary>
    public required string Title { get; init; }
    /// <summary>The briefing.</summary>
    public required Text Text { get; init; }
    /// <summary>Spec 2625: the client faction. Default: none (no reputation, no faction seal).</summary>
    public Faction Faction { get; init; } = Faction.None;
    /// <summary>Contract terms of the offer (spec 26). Null: the economy rolls them.</summary>
    public Terms? Terms { get; init; }
    /// <summary>Spawns that spawn with the offer (spec 2624).</summary>
    public IReadOnlyList<Spawn> Spawns { get; init; } = [];
    public required IReadOnlyList<Step> Steps { get; init; }
    /// <summary>The pay of the mission, shown on the offer. The players collect it at the CollectPay step.</summary>
    public IReadOnlyList<PayDef> Pay { get; init; } = [];
    /// <summary>Spec 38: a roll of this mission whose chance the mission list shows as the offer's risk, for example a trap.</summary>
    public Roll? Risk { get; init; }
    /// <summary>The mission's tier, for its danger and its pay, is the highest tier of its places plus this (at least 1).</summary>
    public int TierOffset { get; init; }
}

/// <summary>Spec 2626: where a mission comes from.</summary>
public abstract record Offer;

/// <summary>Spec 2626: offer kinds.</summary>
public static class Offers
{
    /// <summary>
    /// A board offer at the nearest station of a kind, rolled once when a system generates, in its own random stream. The mission's
    /// spawns are placed from the system center. With a sector flag, only systems of a sector type with that spawn flag roll it. A system
    /// with a spawn flag of <paramref name="notIn"/> never rolls it.
    /// </summary>
    public static Offer Board(Board list, Station at, Tuned<float> chance, SpawnFlag? sector = null, IReadOnlyList<SpawnFlag>? notIn = null) =>
        new BoardOffer(list, at, chance, sector) { NotIn = notIn ?? [] };

    /// <summary>
    /// Spec 85: a board offer at a trade station that a visit rolls. Once per system for the run, the first trade station that a human ship
    /// comes near rolls the chance, in the offer's own random stream, and offers the mission there. The spawns place from that station.
    /// </summary>
    public static Offer StationVisit(Board list, Tuned<float> chance) => new BoardOffer(list, Station.Trade, chance, null) { Roll = BoardRoll.StationVisit };

    /// <summary>
    /// A page outcome starts the mission (<see cref="Outcome.Mission"/>). Its spawns place from the human ship of the player who chose
    /// (<see cref="Anchor.Fleet"/>), and it goes into the log at once, under the category of the list.
    /// </summary>
    public static Offer FromOutcome(Board list) => new FromOutcomeOffer(list);

    /// <summary>
    /// Spec 2613: a C# area starts the mission through the slot (<see cref="Core.MissionSlot.Start"/>), from a point that the area picks.
    /// Otherwise like <see cref="FromOutcome"/>: its spawns place from the human ship nearest to the point, and it goes into the log at once.
    /// </summary>
    public static Offer Slot(Core.MissionSlot slot, Board list) => new FromOutcomeOffer(list, slot);

    /// <summary>
    /// Spec 2613: a C# area offers the mission through the slot (<see cref="Core.MissionSlot.Start"/>) at the station of the kind nearest
    /// to a point that the area picks. Otherwise like <see cref="Board"/>: a board offer there, whose spawns place from the point.
    /// </summary>
    public static Offer BoardSlot(Core.MissionSlot slot, Board list, Station at) => new BoardOffer(list, at, _ => 1f, null) { Roll = BoardRoll.Slot, Slot = slot };

    /// <summary>
    /// Spec 2628: a chain stage names the mission (<see cref="StageDef.Mission"/>), and the chain spawns it from the stage's root. A Station
    /// stage offers it in the chain station's comms, with the station's faction; a Return or Arrival stage puts it into the log, with no
    /// faction. Every stage mission has the metatype HotCargoChain; the stage gives its name, briefing and terms.
    /// </summary>
    public static Offer Stage { get; } = new StageOffer();
}

internal sealed record BoardOffer(Board List, Station At, Tuned<float> Chance, SpawnFlag? Sector) : Offer
{
    internal BoardRoll Roll { get; init; } = BoardRoll.SystemGenerate;
    /// <summary>Spawn flags of systems that never roll the offer (vanilla ProhibitSpawnFlags).</summary>
    internal IReadOnlyList<SpawnFlag> NotIn { get; init; } = [];
    /// <summary>The slot of a <see cref="BoardRoll.Slot"/> offer.</summary>
    internal Core.MissionSlot? Slot { get; init; }
}

/// <summary>When a board offer comes: right after a system generates, at the first station visit of the system, or when a C# area offers it.</summary>
internal enum BoardRoll { SystemGenerate, StationVisit, Slot }
internal sealed record StageOffer : Offer;

/// <summary>Straight into the log: from a page outcome, or from C# through the slot.</summary>
internal sealed record FromOutcomeOffer(Board List, Core.MissionSlot? Slot = null) : Offer;

/// <summary>The vanilla mission category that an offer shows under. Each value is the vanilla category ID in snake case.</summary>
public enum Board
{
    /// <summary>The bounty list, like a shady offer (vanilla category "bounties").</summary>
    Bounties,
    /// <summary>Station jobs (vanilla category "stations").</summary>
    Stations,
    /// <summary>Faction war jobs (vanilla category "faction_wars").</summary>
    FactionWars,
    /// <summary>Exploration (vanilla category "exploration").</summary>
    Exploration,
    /// <summary>Deliveries (vanilla category "deliveries").</summary>
    Deliveries,
    /// <summary>Encounters on the way (vanilla category "encounter").</summary>
    Encounter,
}

/// <summary>A station kind (spec 2626). Each value is the station tag in snake case plus "_station".</summary>
public enum Station
{
    Trade,
    Military,
}

/// <summary>Spec 2625: the client of a mission.</summary>
public abstract record Faction
{
    /// <summary>No client faction: no reputation, no faction seal.</summary>
    public static Faction None { get; } = new NoFaction();
    /// <summary>The faction that owns the offering station; none when it has no owner.</summary>
    public static Faction OfferStation { get; } = new StationFaction(Required: false);
    /// <summary>The faction that owns the offering station; a station with no owner drops the offer.</summary>
    public static Faction OfferStationOnly { get; } = new StationFaction(Required: true);
    /// <summary>The faction of the latest ship of a spawn of the offer (the convoy freighter's faction); none when it has none.</summary>
    public static Faction OwnerOf(Spawn spawn) => new SpawnFaction(spawn);
}

internal sealed record NoFaction : Faction;
internal sealed record StationFaction(bool Required) : Faction;
internal sealed record SpawnFaction(Spawn Spawn) : Faction;

/// <summary>Spec 26: contract terms. Missing fields use the economy default roll.</summary>
public sealed record Terms
{
    public float? AcceptFee { get; init; }
    public float? FlatHeat { get; init; }
    public float? TrailWeight { get; init; }
    public float? InformantChance { get; init; }
    /// <summary>Offers of one rival group exclude each other (spec 26).</summary>
    public string? RivalGroup { get; init; }
}

/// <summary>Spec 2629: mission results.</summary>
public enum Result
{
    Success,
    Fail,
}

/// <summary>Spec 2630: what a step does while the players are out of its system.</summary>
public enum Leave
{
    /// <summary>The step waits; its clocks stop.</summary>
    Pause,
    /// <summary>The mission ends as a success, without pay.</summary>
    EndWithoutPay,
    /// <summary>The step fails.</summary>
    Fail,
    /// <summary>The step ends without its pay; the mission goes on.</summary>
    Skip,
}

/// <summary>Spec 2631: the subjects of a condition.</summary>
public enum Fleet
{
    /// <summary>Any human player significant ship.</summary>
    Any,
}
