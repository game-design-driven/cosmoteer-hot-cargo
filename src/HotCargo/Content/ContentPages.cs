using HotCargo.Chains;
using HotCargo.Events;

namespace HotCargo.Content;

/// <summary>
/// Spec 2610, 2621, 2628: binds content pages and chains to the objects that the events and chains runtime runs (<see cref="EventRules"/>,
/// <see cref="ChainRules"/>). Their load checks (EventLibrary, ChainLibrary) then run on the bound objects.
/// </summary>
internal static class ContentPages
{
    /// <summary>The spawn file that page spawns and carriers name, until the spawns are content (spec 2697, batch 8).</summary>
    const string EventSpawns = "events/spawns.rules";

    /// <param name="own">Hot Cargo's own content: event, flag and stage IDs are the short IDs, which saves and tests name.</param>
    internal static EventRules Page(Page page, bool own)
    {
        var d = page.Required;
        return new EventRules
        {
            ID = Id(page, own),
            Trigger = d.Trigger,
            Category = d.Category,
            Carrier = d.Carrier is { } c ? SpawnName(c) : "",
            CarrierHails = d.CarrierHails,
            HideEffects = d.HideEffects,
            HailLine = Str(d.HailLine),
            HailTarget = d.HailTarget,
            Offer = d.Offer,
            Recalls = d.Recalls,
            CallbackChance = d.CallbackChance,
            JoinDeal = d.JoinDeal,
            Weight = d.Weight,
            WeightPerHeat = d.WeightPerHeat,
            WeightPerTech = d.WeightPerTech,
            MaxPerRun = d.MaxPerRun,
            Need = Need(d.Need, own),
            Title = Str(d.Title),
            Wreck = d.Wreck,
            Text = Str(d.Text),
            Choices = [.. d.Choices.Select(ch => Choice(ch, own))],
            Options = [.. d.Options.Select(o => Option(o, own))],
            OfferLine = Str(d.OfferLine),
        };
    }

    static ChoiceRules Choice(Choice c, bool own) => new()
    {
        Text = Str(c.Text),
        Need = Need(c.Need, own),
        Cost = c.Cost is { } cost ? new CostRules
        {
            Money = cost.Money,
            MoneyPerHeat = cost.MoneyPerHeat,
            Tech = cost.Tech,
            Crew = cost.Crew,
            Resources = Amounts(cost.Resources),
            OfferUnits = cost.OfferUnits,
            JoinDeal = cost.JoinDeal,
        } : null,
        HideIfUnmet = c.HideIfUnmet,
        NeedPoints = c.NeedPoints,
        NeedPointsPerHeat = c.NeedPointsPerHeat,
        ScaleByPoints = c.ScaleByPoints,
        Outcomes = [.. c.Outcomes.Select(o => Outcome(o, own))],
    };

    static OptionRules Option(Option o, bool own) => new()
    {
        Text = Str(o.Text),
        Pay = o.Pay,
        Resource = o.HandOverResource ? OptionRules.HandOverResource : o.Resource?.Value ?? "",
        Unit = o.Unit,
        UnitPerTier = o.UnitPerTier,
        UnitPerHeat = o.UnitPerHeat,
        MinUnits = o.MinUnits,
        MaxUnits = o.MaxUnits,
        StepUnits = o.StepUnits,
        Points = o.Points,
        Effect = o.Effect is { } e ? Outcome(e, own) : null,
        Once = o.Once is { } once ? Outcome(once, own) : null,
        Sure = o.Sure,
        RiskChance = o.RiskChance,
        Risk = o.Risk is { } r ? Outcome(r, own) : null,
        ValueText = o.ValueText,
        Need = Need(o.Need, own),
        HideIfUnmet = o.HideIfUnmet,
    };

    internal static OutcomeRules Outcome(Outcome o, bool own) => new()
    {
        Weight = o.Weight,
        WeightPerHeat = o.WeightPerHeat,
        WeightPerTech = o.WeightPerTech,
        Text = Str(o.Text),
        Money = o.Money,
        MoneyTech = o.MoneyTech,
        Fame = o.Fame,
        Heat = o.Heat,
        Reputation = o.Reputation,
        BuyerPrice = o.BuyerPrice,
        UnlockOffer = o.UnlockOffer,
        OfferPrice = o.OfferPrice,
        ClearWanted = o.ClearWanted,
        Tech = o.Tech,
        Crew = o.Crew,
        CrewLeaves = o.CrewLeaves,
        Resources = Amounts(o.Resources),
        DropNear = o.DropNear?.Value ?? "",
        HullDamage = o.HullDamage,
        Spawn = (o.Spawn, o.Mission) switch
        {
            (null, null) => "",
            ({ } s, null) => SpawnName(s),
            (null, { } m) => ContentRuntime.OutcomeMission(m),
            _ => throw new InvalidOperationException("an outcome spawns a spawn or starts a mission, not both"),
        },
        Next = o.Next is { } next ? Id(next, own) : "",
        SetFlags = [.. o.SetFlags.Select(f => Id(f, own))],
        ClearFlags = [.. o.ClearFlags.Select(f => Id(f, own))],
        HandOver = o.HandOver,
        HandOverPay = o.HandOverPay,
        ContactTurns = o.ContactTurns,
        Chat = o.Chat,
        ChainResult = o.Result is { } r ? Last(r) : "",
        Effect = o.Effect?.Value ?? "",
    };

    static NeedRules? Need(Need? n, bool own) => n is null ? null : new NeedRules
    {
        Money = n.Money,
        Tech = n.Tech,
        VaultSpace = n.VaultSpace,
        Crew = n.Crew,
        Bunks = n.Bunks,
        MinHeat = n.MinHeat,
        MaxHeat = n.MaxHeat,
        MinSector = n.MinSector,
        MaxSector = n.MaxSector,
        Resources = Amounts(n.Resources),
        Parts = [.. n.Parts.Select(p => p.Value)],
        Flags = [.. n.Flags.Select(f => Id(f, own))],
        NotFlags = [.. n.NotFlags.Select(f => Id(f, own))],
        FlagAges = [.. n.FlagAges.Select(a => new FlagAge { Flag = Id(a.Flag, own), MinSectors = a.MinSectors })],
        MinSectorsLeft = n.MinSectorsLeft,
        MaxSectorsLeft = n.MaxSectorsLeft,
        Wanted = n.Wanted,
        HeatBuyOpen = n.HeatBuyOpen,
    };

    static ResourceAmount[] Amounts(IReadOnlyList<Amount> list) =>
        [.. list.Select(a => new ResourceAmount { ID = a.Resource.Value, Amount = a.Units, PerTier = a.PerTier })];

    internal static ChainRules Chain(Chain chain, bool own)
    {
        var d = chain.Required;
        return new ChainRules
        {
            ID = Id(chain, own),
            Title = d.Title,
            Weight = d.Weight,
            MinSector = d.MinSector,
            MaxSector = d.MaxSector,
            Stations = [.. d.Stations],
            Stages = [.. d.Stages.Select(s => Stage(s, own))],
        };
    }

    static StageRules Stage(Stage stage, bool own)
    {
        var d = stage.Required;
        return new StageRules
        {
            ID = StageId(stage),
            Title = d.Title,
            Text = Str(d.Text),
            Mission = d.Mission?.FullId ?? "",
            Generator = d.Mission is { } m ? ContentRuntime.StageGenerator(m, d.Where) : null,
            Page = d.Page is { } p ? Id(p, own) : "",
            Where = d.Where,
            AfterSectors = d.AfterSectors,
            Terms = d.Terms is { } t ? new Contracts.ContractTermsRules
            {
                AcceptFee = t.AcceptFee,
                FlatHeat = t.FlatHeat,
                TrailWeight = t.TrailWeight,
                InformantChance = t.InformantChance,
                RivalGroup = t.RivalGroup,
            } : null,
            Results = [.. d.Rows.Select(r => new ResultRules
            {
                On = r.OnPage is { } pr ? Last(pr) : (r.On ?? throw new InvalidOperationException($"{stage.Name}: a row needs On or OnPage")).ToString().ToLowerInvariant(),
                IfFlags = [.. r.IfFlags.Select(Last)],
                NotFlags = [.. r.NotFlags.Select(Last)],
                Next = r.Next is { } n ? StageId(n) : "",
                Story = r.Story,
                Effects = r.Effects is { } e ? Outcome(e, own) : null,
                Reputation = r.Reputation,
                SetFlags = [.. r.SetFlags.Select(Last)],
                ClearFlags = [.. r.ClearFlags.Select(Last)],
            })],
        };
    }

    /// <summary>The stage ID that saves and tests name: the last part of the handle ID ("fence_ledger.courier" gives "courier").</summary>
    static string StageId(Stage s) => Last(s);

    /// <summary>
    /// The last part of a handle ID. Stages, page results and chain flags are unique inside their chain, and saves, tests and telemetry
    /// name them by this part.
    /// </summary>
    static string Last(Handle h)
    {
        string id = h.Id ?? throw new InvalidOperationException($"a {h.Kind} has no ID: it is not a field of a story");
        return id[(id.LastIndexOf('.') + 1)..];
    }

    /// <summary>The event ID of a page, which the hand-over runtime names (spec 1100).</summary>
    internal static string PageId(Page page, bool own) => Id(page, own);

    static string Id(Handle h, bool own) => (own ? h.Id : h.FullId) ?? throw new InvalidOperationException($"a {h.Kind} has no ID: it is not a field of a story");

    static string Str(Text? t) => t?.Render(token => token.Use != TokenUse.Mission ? "{" + token.PageKey + "}"
        : throw new InvalidOperationException($"the mission token {token.Key} cannot show on a page (spec 2618)")) ?? "";

    static string SpawnName(Spawn s) => s.Required switch
    {
        LegacySpawn { File: EventSpawns } l => l.Node,
        var d => throw new InvalidOperationException($"{s.Name}: a page can spawn only from {EventSpawns} yet, not a {d.GetType().Name}"),
    };
}
