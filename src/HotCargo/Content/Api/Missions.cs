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
    /// <summary>Contract terms of the offer (spec 26). Null: the economy rolls them.</summary>
    public Terms? Terms { get; init; }
    /// <summary>Spawns that spawn with the offer (spec 2624).</summary>
    public IReadOnlyList<Spawn> Spawns { get; init; } = [];
    public required IReadOnlyList<Step> Steps { get; init; }
    /// <summary>The pay of the mission, shown on the offer. The players collect it at the CollectPay step.</summary>
    public IReadOnlyList<PayDef> Pay { get; init; } = [];
    /// <summary>Spec 38: a roll of this mission whose chance the mission list shows as the offer's risk, for example a trap.</summary>
    public Roll? Risk { get; init; }
}

/// <summary>Spec 2626: where a mission comes from.</summary>
public abstract record Offer;

/// <summary>Spec 2626: offer kinds.</summary>
public static class Offers
{
    /// <summary>
    /// A board offer at the nearest station of a kind, rolled once when a system generates, in its own random stream. The mission's
    /// spawns are placed from the system center.
    /// </summary>
    public static Offer Board(Board list, Station at, Tuned<float> chance) => new BoardOffer(list, at, chance);
}

internal sealed record BoardOffer(Board List, Station At, Tuned<float> Chance) : Offer;

/// <summary>The vanilla mission category that an offer shows under.</summary>
public enum Board
{
    /// <summary>The bounty list, like a shady offer (vanilla category "bounties").</summary>
    Bounty,
}

/// <summary>A station kind (spec 2626).</summary>
public enum Station
{
    Trade,
}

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
