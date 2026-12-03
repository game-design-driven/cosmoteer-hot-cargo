using HotCargo.Events;

namespace HotCargo.Content;

/// <summary>Spec 2621: an event page.</summary>
public sealed class Page : Handle<PageDef>
{
    internal override string Kind => "page";
}

/// <summary>Spec 2621, 2628: a result that a chain page gives. The ID is the result name.</summary>
public sealed class PageResult : Handle
{
    internal override string Kind => "page result";
    internal override bool NeedsDefinition => false;
}

/// <summary>Spec 2628: a run flag. Its ID is the flag name, so a page can test what another page set.</summary>
public sealed class Flag : Handle
{
    internal override string Kind => "flag";
    internal override bool NeedsDefinition => false;
}

/// <summary>
/// Spec 2621: a page, with the fields of an event page (spec 22). Each field keeps its runtime meaning; references are handles or game IDs.
/// </summary>
public sealed record PageDef
{
    public EventTrigger Trigger { get; init; }
    /// <summary>Spec 2613: the C# slot that opens this page (the station attack's hail).</summary>
    public Core.PageSlot? Slot { get; init; }
    public EventCategory Category { get; init; }
    /// <summary>The ship that carries the page (spec 767). It must make one ship.</summary>
    public Spawn? Carrier { get; init; }
    public bool CarrierHails { get; init; } = true;
    public bool HideEffects { get; init; }
    public Text? HailLine { get; init; }
    public HailTarget HailTarget { get; init; }
    public OfferKind Offer { get; init; }
    public MemoryKind Recalls { get; init; }
    public float CallbackChance { get; init; }
    public bool JoinDeal { get; init; }
    public float Weight { get; init; } = 10f;
    public float WeightPerHeat { get; init; }
    public float WeightPerTech { get; init; }
    public int MaxPerRun { get; init; } = 1;
    public Need? Need { get; init; }
    public required Text Title { get; init; }
    /// <summary>Spec 2353: a Signal page with a hulk kind opens no page; the signal spawns a wreck of that kind.</summary>
    public string Wreck { get; init; } = "";
    public Text? Text { get; init; }
    public IReadOnlyList<Choice> Choices { get; init; } = [];
    public IReadOnlyList<Option> Options { get; init; } = [];
    public Text? OfferLine { get; init; }
}

/// <summary>A choice of a page: its button, its need and cost, and the weighted outcomes.</summary>
public sealed record Choice(Text Text)
{
    public Need? Need { get; init; }
    public Cost? Cost { get; init; }
    public bool HideIfUnmet { get; init; }
    public float NeedPoints { get; init; }
    public float NeedPointsPerHeat { get; init; }
    public bool ScaleByPoints { get; init; }
    /// <summary>Spec 2622: true marks a choice whose outcomes differ as a gamble.</summary>
    public bool Gamble { get; init; }
    public IReadOnlyList<Outcome> Outcomes { get; init; } = [];
}

/// <summary>A condition of a page, a choice or an option.</summary>
public sealed record Need
{
    public float Money { get; init; }
    public int Tech { get; init; }
    public int VaultSpace { get; init; }
    public int Crew { get; init; }
    public int Bunks { get; init; }
    public float MinHeat { get; init; }
    public float MaxHeat { get; init; }
    public int MinSector { get; init; }
    public int MaxSector { get; init; }
    public IReadOnlyList<Amount> Resources { get; init; } = [];
    public IReadOnlyList<PartId> Parts { get; init; } = [];
    public IReadOnlyList<Flag> Flags { get; init; } = [];
    public IReadOnlyList<Flag> NotFlags { get; init; } = [];
    public IReadOnlyList<(Flag Flag, int MinSectors)> FlagAges { get; init; } = [];
    public int MinSectorsLeft { get; init; }
    public int MaxSectorsLeft { get; init; } = -1;
    public bool Wanted { get; init; }
    public bool HeatBuyOpen { get; init; }
}

/// <summary>A resource amount, with an extra amount per sector tier above 1.</summary>
public sealed record Amount(ResourceId Resource, int Units, float PerTier = 0f);

/// <summary>What a choice costs for sure. The button shows it.</summary>
public sealed record Cost
{
    public float Money { get; init; }
    public float MoneyPerHeat { get; init; }
    public int Tech { get; init; }
    public int Crew { get; init; }
    public IReadOnlyList<Amount> Resources { get; init; } = [];
    public bool OfferUnits { get; init; }
    public bool JoinDeal { get; init; }
}

/// <summary>A multiselect option of a page (spec 810).</summary>
public sealed record Option(Text Text)
{
    public PayKind Pay { get; init; }
    /// <summary>The resource that the option pays with (Pay = Resource).</summary>
    public ResourceId? Resource { get; init; }
    /// <summary>Spec 2384: true pays with the resource of the page's goods hand-over.</summary>
    public bool HandOverResource { get; init; }
    public float Unit { get; init; } = 1f;
    public float UnitPerTier { get; init; }
    public float UnitPerHeat { get; init; }
    public float MinUnits { get; init; } = 1f;
    public float MaxUnits { get; init; } = 1f;
    public float StepUnits { get; init; } = 1f;
    public float Points { get; init; } = 1f;
    public Outcome? Effect { get; init; }
    public Outcome? Once { get; init; }
    public bool Sure { get; init; }
    public float RiskChance { get; init; }
    public Outcome? Risk { get; init; }
    public string ValueText { get; init; } = "";
    public Need? Need { get; init; }
    public bool HideIfUnmet { get; init; }
}

/// <summary>Spec 2623: one outcome of a page choice: a weight, a text and its effects.</summary>
public sealed record Outcome
{
    public float Weight { get; init; } = 1f;
    public float WeightPerHeat { get; init; }
    public float WeightPerTech { get; init; }
    public Text? Text { get; init; }
    public float Money { get; init; }
    public float MoneyTech { get; init; }
    public float Fame { get; init; }
    public float Heat { get; init; }
    public float Reputation { get; init; }
    public float BuyerPrice { get; init; }
    public bool UnlockOffer { get; init; }
    public bool OfferPrice { get; init; }
    public bool ClearWanted { get; init; }
    public int Tech { get; init; }
    public int Crew { get; init; }
    public int CrewLeaves { get; init; }
    public IReadOnlyList<Amount> Resources { get; init; } = [];
    /// <summary>Loose crates drop next to the ship with this tag instead of going aboard.</summary>
    public Tag? DropNear { get; init; }
    public float HullDamage { get; init; }
    public Spawn? Spawn { get; init; }
    /// <summary>Spec 2626: starts this mission (<see cref="Offers.FromOutcome"/>) near the human ship of the player who chose.</summary>
    public Mission? Mission { get; init; }
    public Page? Next { get; init; }
    public IReadOnlyList<Flag> SetFlags { get; init; } = [];
    public IReadOnlyList<Flag> ClearFlags { get; init; } = [];
    public bool HandOver { get; init; }
    public float HandOverPay { get; init; }
    public ContactReaction ContactTurns { get; init; }
    public bool Chat { get; init; }
    public PageResult? Result { get; init; }
    public PageEffect? Effect { get; init; }
}

/// <summary>A C# effect that an area registers (spec 1360). Content names one through the generated <c>Game.Effects</c>.</summary>
public readonly record struct PageEffect(string Value) : IGameId;
