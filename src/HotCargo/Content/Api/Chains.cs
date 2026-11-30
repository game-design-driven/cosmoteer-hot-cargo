using HotCargo.Chains;

namespace HotCargo.Content;

/// <summary>Spec 2628: a story chain that a station starts.</summary>
public sealed class Chain : Handle<ChainDef>
{
    internal override string Kind => "chain";
}

/// <summary>Spec 2628: a stage of a chain. Its ID is the stage ID that saves and telemetry keep.</summary>
public sealed class Stage : Handle<StageDef>
{
    internal override string Kind => "stage";
}

/// <summary>Spec 2628: a flag of one chain instance. Its ID is the flag name.</summary>
public sealed class ChainFlag : Handle
{
    internal override string Kind => "chain flag";
    internal override bool NeedsDefinition => false;
}

/// <summary>Spec 2628: a chain, with the fields of a chain today (spec 25).</summary>
public sealed record ChainDef
{
    public required string Title { get; init; }
    public float Weight { get; init; } = 10f;
    public int MinSector { get; init; }
    public int MaxSector { get; init; }
    /// <summary>The station kinds where the chain can start. Empty: every kind.</summary>
    public IReadOnlyList<StationKind> Stations { get; init; } = [];
    /// <summary>The stages. The first one starts the chain.</summary>
    public required IReadOnlyList<Stage> Stages { get; init; }
}

/// <summary>
/// Spec 2628: a stage. It names a mission (still a generator of <c>mod/chains/missions.rules</c> until batch 9 of spec 2697) or a page.
/// Title and Text are the comms label and briefing of a mission stage.
/// </summary>
public sealed record StageDef
{
    public LegacyMission? Mission { get; init; }
    public Page? Page { get; init; }
    public string Title { get; init; } = "";
    public Text? Text { get; init; }
    public StageWhere Where { get; init; }
    public int AfterSectors { get; init; } = 1;
    public Terms? Terms { get; init; }
    public required IReadOnlyList<Row> Rows { get; init; }
}

/// <summary>
/// Spec 2628: a result row. On is a mission result or a page result. The first row whose result matches and whose flags hold wins.
/// </summary>
public sealed record Row
{
    /// <summary>A mission result: success, fail, timeout, lost, abandoned or any (spec 166).</summary>
    public StageResult? On { get; init; }
    /// <summary>A result of the stage's page.</summary>
    public PageResult? OnPage { get; init; }
    public IReadOnlyList<ChainFlag> IfFlags { get; init; } = [];
    public IReadOnlyList<ChainFlag> NotFlags { get; init; } = [];
    /// <summary>The next stage. Null ends the chain.</summary>
    public Stage? Next { get; init; }
    public string Story { get; init; } = "";
    public Outcome? Effects { get; init; }
    public float Reputation { get; init; }
    public IReadOnlyList<ChainFlag> SetFlags { get; init; } = [];
    public IReadOnlyList<ChainFlag> ClearFlags { get; init; } = [];
}

/// <summary>Spec 166: the results of a chain stage mission. Any matches every result.</summary>
public enum StageResult { Success, Fail, Timeout, Lost, Abandoned, Any }

/// <summary>Spec 2697: a chain stage mission that is still a generator of mod/chains/missions.rules. Batch 9 removes it.</summary>
public sealed record LegacyMission(string Generator);
