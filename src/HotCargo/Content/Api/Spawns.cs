namespace HotCargo.Content;

/// <summary>Spec 2624: a spawn: ships or objects that a mission places.</summary>
public sealed class Spawn : Handle<SpawnDef>
{
    internal override string Kind => "spawn";
}

/// <summary>Spec 2624: a spawn definition. Each kind builds a vanilla spawner.</summary>
public abstract record SpawnDef
{
    /// <summary>Where the placement starts.</summary>
    public Anchor Anchor { get; init; } = Anchor.SystemCenter;
    /// <summary>The distance from the anchor.</summary>
    public Range Distance { get; init; } = 0..0;
    /// <summary>Keep at least this far from objects with each tag.</summary>
    public IReadOnlyList<(Tag Tag, int Distance)> AwayFrom { get; init; } = [];
    /// <summary>Keep at least this far from nebulas of each type.</summary>
    public IReadOnlyList<(NebulaId Nebula, int Distance)> AwayFromNebulas { get; init; } = [];
}

/// <summary>A doodad marker, for example a target area.</summary>
public sealed record MarkerSpawn(DoodadId Doodad, int Size, bool Hidden) : SpawnDef;

/// <summary>
/// Batch 1 of spec 2697: a spawner that is still a rules file, until its batch moves it to content. The file path is relative to
/// the mod folder; the root node holds a <c>Spawners</c> list.
/// </summary>
public sealed record LegacySpawn(string File, string Node) : SpawnDef;

/// <summary>Spec 2624: the start point of a placement.</summary>
public enum Anchor
{
    /// <summary>The center of the system.</summary>
    SystemCenter,
    /// <summary>The human ship nearest to the place where the effect happens (for an outcome spawn).</summary>
    Fleet,
}

/// <summary>Spec 2624: spawn factories.</summary>
public static class Spawns
{
    /// <summary>A doodad marker of a size. Hidden: shows only in fog and only after the players explore it.</summary>
    public static MarkerSpawn Marker(DoodadId doodad, int size, bool hidden) => new(doodad, size, hidden);
}

/// <summary>Spec 2697: names content that is still in rules files. Batch 11 removes this class.</summary>
public static class Legacy
{
    public static LegacySpawn Spawn(string file, string node) => new(file, node);

    /// <summary>A chain stage mission that is still a generator of mod/chains/missions.rules.</summary>
    public static LegacyMission Mission(string generator) => new(generator);
}
