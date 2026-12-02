namespace HotCargo.Content;

/// <summary>Spec 2624: a spawn: ships or objects that a mission places.</summary>
public sealed class Spawn : Handle<SpawnDef>
{
    internal override string Kind => "spawn";
}

/// <summary>
/// Spec 2624: a spawn definition. Each kind builds a vanilla spawner; the binding writes it as rules text, so vanilla reads and checks
/// every value. The fields are the vanilla fields that Hot Cargo's missions use; a new one comes when a mission needs it.
/// </summary>
public abstract record SpawnDef
{
    /// <summary>Where the placement starts: the parent spawn (default), the system center, or the nearest object with a tag.</summary>
    public Anchor Anchor { get; init; } = Anchor.Parent;
    /// <summary>With <see cref="Anchor.Tag"/>: the tag whose nearest object is the anchor.</summary>
    public Tag? AnchorTag { get; init; }
    /// <summary>The distance from the anchor, from Min to Max.</summary>
    public Dist Distance { get; init; } = Dist.Zero;
    public Dist DistanceMax { get; init; } = Dist.Zero;
    /// <summary>How many: from Count to CountMax (CountMax 0: exactly Count).</summary>
    public int Count { get; init; } = 1;
    public int CountMax { get; init; }
    /// <summary>The offer drops when fewer objects than this place (vanilla drops a mission whose objective finds too few).</summary>
    public int AtLeast { get; init; } = 1;
    /// <summary>The chance that the spawn happens at all. Null: always.</summary>
    public float? Chance { get; init; }
    /// <summary>Keep at least this far from each place.</summary>
    public IReadOnlyList<(TagOrSpawn Of, Dist Distance)> AwayFrom { get; init; } = [];
    /// <summary>Stay at most this far from each place.</summary>
    public IReadOnlyList<(TagOrSpawn Of, Dist Distance)> NearTo { get; init; } = [];
    /// <summary>Keep at least this far from nebulas of each type.</summary>
    public IReadOnlyList<(NebulaId Nebula, Dist Distance)> AwayFromNebulas { get; init; } = [];
    /// <summary>Stay inside a nebula of one of these types (vanilla MaxDistanceFromNebulas 0: any of them counts).</summary>
    public IReadOnlyList<NebulaId> InNebulas { get; init; } = [];
    /// <summary>The objects of the spawn keep at least this far from each other.</summary>
    public Dist SiblingGap { get; init; } = Dist.Zero;
    /// <summary>Spawns placed from this one (vanilla SubSpawners). Each is a handle, so steps can name it.</summary>
    public IReadOnlyList<Spawn> Children { get; init; } = [];
    /// <summary>Extra tags that other code searches (for example the convoy freighter tag of requirement 1885).</summary>
    public IReadOnlyList<Tag> Tags { get; init; } = [];
    /// <summary>The ships of this spawn and its children share one faction (vanilla SynchronizeFactions).</summary>
    public bool SameFaction { get; init; }
    /// <summary>The ships of this spawn and its children share one allegiance (vanilla SynchronizeAllegiance).</summary>
    public bool SameAllegiance { get; init; }
    /// <summary>Spec 2613: the C# slot that spawns this spawn (the relic ship, the station raiders).</summary>
    public Core.SpawnSlot? Slot { get; init; }
}

/// <summary>
/// What a distance rule measures from: the objects with a game tag, or the objects of a content spawn (of any mission). Not a step
/// place (spec 2633): vanilla placement measures only from tags.
/// </summary>
public readonly record struct TagOrSpawn
{
    internal Tag? Tag { get; init; }
    internal Spawn? Spawn { get; init; }

    public static implicit operator TagOrSpawn(Tag tag) => new() { Tag = tag };
    public static implicit operator TagOrSpawn(Spawn spawn) => new() { Spawn = spawn };
}

/// <summary>
/// An object that the world already has: the nearest object with the tag to the parent spawn (the offering station for a mission's own
/// spawns), when the offer spawns. With AwayFrom, the nearest that keeps the gaps; when none keeps them, the one that comes closest. It
/// belongs to the world, so the mission never removes it. The offer drops when none exists.
/// </summary>
public sealed record ExistingSpawn(Tag Tag) : SpawnDef;

/// <summary>A group: a placement with no object of its own; its children place from it (vanilla Type = None).</summary>
public sealed record GroupSpawn : SpawnDef;

/// <summary>
/// A hostile base: the vanilla military station spawner (sysgen_military_stations.rules, BaseMilitaryStation: the station, its defense
/// platforms, its asteroids and its POI) on a unique hostile side, a landmark that shows when discovered. It carries the vanilla tags
/// station and military_station. Its ships are the station.
/// </summary>
public sealed record BaseSpawn : SpawnDef;

/// <summary>World doodads of weighted types, for example asteroids (vanilla Type = Doodads with DoodadTypes). Each object is a marker of the spawn.</summary>
public sealed record DoodadsSpawn(IReadOnlyList<(DoodadId Type, int Weight)> Types) : SpawnDef;

/// <summary>When the map and the HUD show a marker (the vanilla POI parameters).</summary>
public enum MarkerVisibility
{
    /// <summary>Always.</summary>
    Shown,
    /// <summary>Only while no ship of the local player sees its place (vanilla ShowOnlyInFog).</summary>
    FogOnly,
    /// <summary>Not before the players explore its place, then as undiscovered until they see it (vanilla Undiscovered, HideIfUnexplored).</summary>
    Undiscovered,
    /// <summary><see cref="Undiscovered"/>, and only in fog after that (all three vanilla flags). The target areas.</summary>
    Hidden,
    /// <summary>A "?" place: only where the players have not explored, and it goes when they find it (HideIfUnexplored, AutoRemoveWhenDiscovered).</summary>
    Unknown,
}

/// <summary>A doodad marker, for example a target area.</summary>
public sealed record MarkerSpawn(DoodadId Doodad, int Size, MarkerVisibility Visibility) : SpawnDef
{
    /// <summary>The marker moves onto a route from a ship of the offer when the offer spawns (spec 2633); without one the offer drops.</summary>
    public Route? OnRoute { get; init; }
    /// <summary>The marker goes away when every ship of this spawn is gone (vanilla AutoRemoveWhenTagDestroyed).</summary>
    public Spawn? RemoveWith { get; init; }
}

/// <summary>Spec 2633: a destination on a route from a ship of the offer, computed when the offer spawns.</summary>
public abstract record Route(Spawn From)
{
    /// <summary>
    /// Spec 36: the convoy route. The destination lies at Missions.EscortRouteShare of the nearest gate's distance from the center, with the
    /// straight route the route sun clearance from every sun; the first direction tried is toward the marker's rules place.
    /// </summary>
    public static Route Convoy(Spawn from) => new ConvoyRoute(from);

    /// <summary>Spec 1890: among the convoy route destinations, the one whose straight route passes the most encounters.</summary>
    public static Route Watched(Spawn from) => new WatchedRoute(from);
}

internal sealed record ConvoyRoute(Spawn From) : Route(From);
internal sealed record WatchedRoute(Spawn From) : Route(From);

/// <summary>Ships (vanilla Type = Ships).</summary>
public sealed record ShipsSpawn : SpawnDef
{
    public Allegiance Allegiance { get; init; } = Allegiance.Neutral;
    /// <summary>One design of <c>Game.Ships</c>, or null for a pick by <see cref="Criteria"/>.</summary>
    public ShipId? Design { get; init; }
    public ShipPick? Criteria { get; init; }
    public ShipAi? Ai { get; init; }
    /// <summary>Ship names to pick from. Empty: vanilla names.</summary>
    public IReadOnlyList<string> Names { get; init; } = [];
    /// <summary>Vanilla ship labels, for example "abandoned" (the hulk of a loot wreck, spec 1124).</summary>
    public IReadOnlyList<string> Labels { get; init; } = [];
    /// <summary>The ships give a standard mission's kill fame (the vanilla tier tables).</summary>
    public bool StandardFame { get; init; }
    /// <summary>The ships keep their damage in stasis (vanilla RememberPhysicalState). A derelict always does.</summary>
    public bool KeepsDamage { get; init; }
    /// <summary>A derelict: no crew, not at full build, its health in this range (vanilla SpawnCrew, InitToMax, RandomHealthRange).</summary>
    public (float Min, float Max)? Derelict { get; init; }
    /// <summary>
    /// Spec 1120: real cargo in the hold, Min to Max units, which stays in stasis (vanilla ResourceLoadout, RememberResourcesAndCrew). A
    /// wreck drops it at the vanilla drop rates.
    /// </summary>
    public (ResourceId Resource, int Min, int Max)? Cargo { get; init; }
    /// <summary>The hold keeps what is in it in stasis (vanilla RememberResourcesAndCrew), also without <see cref="Cargo"/>: an item that a step puts there.</summary>
    public bool KeepsCargo { get; init; }
}

/// <summary>
/// Spec 1882, 2635: a wave of raiders that C# picks and places (no rules text): the ships of the size (scaled for co-op), at most MaxLive
/// of the mission's raiders live, of the mission's tier plus TierOffset, with one of the ship tags, Min to Max from the place of the
/// effect near its heading. They are the mission's raiders: one allegiance for each mission, hostile to everyone. An outcome spawns it.
/// </summary>
public sealed record WaveSpawn(Tuned<Wave> Size) : SpawnDef
{
    /// <summary>Spec 36, 137: the wave ships want the first ship of this spawn like a ship with Factor times their firepower. Null: vanilla targeting.</summary>
    public WaveFocus? Wants { get; init; }
    /// <summary>How the wave ships fly.</summary>
    public WaveAi Ai { get; init; } = WaveAi.Raid;
    /// <summary>The waves come from the side of this spawn's place (the Listening Post base). Null: the heading of the effect, else a side from the mission's stream.</summary>
    public Spawn? From { get; init; }
}

/// <summary>
/// Spec 1860: an asteroid field of the world: of the fields with the tag and the POI type (vanilla ship graveyards carry the field tag
/// too), the nearest to the parent or the offering station that has ore, no hostile ship of its own spawner group and no sun heat
/// (MiningFields). Its place is the field center; it keeps the field radius and the field's most common ore. No such field: no offer.
/// </summary>
public sealed record FieldSpawn(Tag FieldTag, DoodadId FieldPoi) : SpawnDef;

/// <summary>
/// Spec 1868: the Ore Tender (MinerShip), a civilian of the offering station's faction with the miner AI. It works the ore of the field
/// spawn, which the mission lists before it. It spawns with an empty hold.
/// </summary>
public sealed record MinerSpawn(Spawn Field, MinerStart Start) : SpawnDef;

/// <summary>Where a <see cref="MinerSpawn"/> starts.</summary>
public abstract record MinerStart
{
    /// <summary>Spec 137: at the field edge on the station side, this gap out from the edge, facing the field.</summary>
    public static MinerStart FieldEdge(Tuned<float> gap) => new FieldEdgeStart(gap);

    /// <summary>Spec 1860: Min to Max from the station center on a random side, facing a random way.</summary>
    public static MinerStart NearStation(Tuned<float> min, Tuned<float> max) => new NearStationStart(min, max);
}

internal sealed record FieldEdgeStart(Tuned<float> Gap) : MinerStart;
internal sealed record NearStationStart(Tuned<float> Min, Tuned<float> Max) : MinerStart;

/// <summary>How the ships of a <see cref="WaveSpawn"/> fly.</summary>
public enum WaveAi
{
    /// <summary>They attack around the place where they spawn (vanilla Normal AI).</summary>
    Raid,
    /// <summary>No AI modules: no fight, no flee, no surrender. Only the step's move orders fly them (the Close the Pass freighters).</summary>
    Runner,
}

/// <summary>Spec 36, 137: the target that the ships of a wave want, and how much (a factor of their own firepower; 0: vanilla).</summary>
public sealed record WaveFocus(Spawn Target, Tuned<float> Factor);

/// <summary>
/// The size of a <see cref="WaveSpawn"/> (spec 132). Ships = ShipsBase + ShipsPerTier × mission tier, rounded; the ship tier =
/// TierBase + TierPerTier × mission tier, rounded, in 1..TierMax. Co-op scales the ships and MaxLive (spec 334).
/// </summary>
public sealed record Wave(float ShipsBase, float ShipsPerTier, int MaxLive, float TierBase, float TierPerTier, int TierMax, IReadOnlyList<ShipTag> ShipTags,
    float Min, float Max)
{
    /// <summary>A tier without a ship of the tags picks the nearest tier, lower first, then higher (trade hulls start above tier 1). False: lower tiers only.</summary>
    public bool NearTier { get; init; }

    /// <summary>A fixed count of ships at the mission tier plus an offset (the escort raids). The ship tags come from tunables.</summary>
    public static Wave Fixed(int ships, int maxLive, int tierOffset, IReadOnlyList<string> shipTags, float min, float max) =>
        new(ships, 0f, maxLive, tierOffset, 1f, int.MaxValue, Game.ShipTags(shipTags), min, max);

    /// <summary>The wave of a hold-out profile (spec 132, 140), 1800 to 2400 from its place.</summary>
    public static Wave HoldOut(Missions.Mechanics.HoldOutTunables p) =>
        new(p.ShipsBase, p.ShipsPerTier, p.MaxLiveShips, p.ShipTierBase, p.ShipTierPerTier, p.ShipTierMax, Game.ShipTags(p.ShipTags), 1800f, 2400f);
}

/// <summary>How a ship spawn picks its built-in ships (vanilla ShipCriteria).</summary>
public sealed record ShipPick
{
    /// <summary>The local faction's weights decide the faction.</summary>
    public bool LocalFaction { get; init; } = true;
    /// <summary>The tier: the system's tier (the tier field) plus this offset.</summary>
    public int TierOffset { get; init; }
    /// <summary>A fixed tier range instead of the tier field (vanilla Tier = [min, max] without UseTierField). Null: the tier field.</summary>
    public (int Min, int Max)? Tiers { get; init; }
    /// <summary>No tier rule: any tier (a mod design of its own tag, such as the Escape Pod).</summary>
    public bool AnyTier { get; init; }
    public bool AllowTierRangeExpansion { get; init; } = true;
    /// <summary>The ship must carry one of these built-in ship tags.</summary>
    public IReadOnlyList<ShipTag> Tags { get; init; } = [];
    /// <summary>Each ship type equally likely (vanilla UseEvenShipTypeDistribution).</summary>
    public bool EvenTypes { get; init; }
    /// <summary>The tier follows the strength of the players' fleet (the vanilla fleet tier remap table).</summary>
    public bool FleetTier { get; init; }
}

/// <summary>The AI of a ship spawn.</summary>
public sealed record ShipAi(ShipAiId Type)
{
    public float SurrenderChance { get; init; }
    /// <summary>Null: the vanilla default.</summary>
    public int? PatrolRadius { get; init; }
    /// <summary>Null: the vanilla default (no range from the origin).</summary>
    public int? AcquireRange { get; init; }
    public int? UnacquireRange { get; init; }
    /// <summary>The spawn whose object is the AI origin (vanilla PatrolOriginTag), or null for the ship's own spawn place.</summary>
    public Spawn? Origin { get; init; }
}

/// <summary>Vanilla ship allegiances. The load check matches each name with vanilla ShipSpawner.ShipAllegiance.</summary>
public enum Allegiance { Neutral, Barbarian, Junk, FactionMilitary, FactionCivilian, Unique }

/// <summary>Spec 2624: the start point of a placement.</summary>
public enum Anchor
{
    /// <summary>The parent spawn; for a mission's own spawns, the system center.</summary>
    Parent,
    /// <summary>The nearest object with <see cref="SpawnDef.AnchorTag"/>.</summary>
    Tag,
    /// <summary>The human ship nearest to the place where the effect happens (for an outcome spawn).</summary>
    Fleet,
}

/// <summary>
/// Spec 105, 2624: a distance. The system scale rules (mod/contracts/system_scale.rules) apply by kind, so content says what a
/// distance means and the scale stays in one place.
/// </summary>
public readonly record struct Dist(DistKind Kind, float Value)
{
    /// <summary>With DistKind.Tuned: the tunable that gives the value.</summary>
    internal Tuned<float>? Selector { get; init; }

    public static Dist Zero => new(DistKind.Fixed, 0f);
    /// <summary>A hull clearance or a short hop: the value as it is.</summary>
    public static Dist Of(float value) => new(DistKind.Fixed, value);
    /// <summary>A distance from the system center or a long trip: the vanilla-size value times the system scale.</summary>
    public static Dist System(float value) => new(DistKind.Scaled, value);
    /// <summary>A gap between gameplay objects: the vanilla-size gap times the system scale.</summary>
    public static Dist Gap(float value) => new(DistKind.Scaled, value);
    /// <summary>A gap from a sun: the larger of the scaled gap and the sun clearance, so nothing lands in the heat.</summary>
    public static Dist SunGap(float value) => new(DistKind.SunGap, value);

    /// <summary>
    /// A hull clearance or a short hop from a tunable. Limit: the spawn rules are written once at game start with the default tunables,
    /// so a change in the settings window applies at the next game start. Revisit when a player tunes such a distance in a run.
    /// </summary>
    public static Dist Tuned(Tuned<float> value) => new(DistKind.Tuned, 0f) { Selector = value };

    /// <summary>A plain number is a fixed distance.</summary>
    public static implicit operator Dist(int value) => Of(value);
}

public enum DistKind { Fixed, Scaled, SunGap, Tuned }

/// <summary>Spec 2624: spawn factories.</summary>
public static class Spawns
{
    /// <summary>A doodad marker of a size that the map and the HUD show as the visibility says.</summary>
    public static MarkerSpawn Marker(DoodadId doodad, int size, MarkerVisibility visibility) => new(doodad, size, visibility);

    public static ShipsSpawn Ships(Allegiance allegiance) => new() { Allegiance = allegiance };

    /// <summary>World doodads, each of a type picked by weight (the Helion Ore asteroids of Sun Mining).</summary>
    public static DoodadsSpawn Doodads(params (DoodadId Type, int Weight)[] types) => new(types);

    public static GroupSpawn Group() => new();

    /// <summary>A hostile base of the vanilla military station shape.</summary>
    public static BaseSpawn Base() => new();

    /// <summary>A wave of the mission's raiders that C# picks and places (spec 1882).</summary>
    public static WaveSpawn Wave(Tuned<Wave> size) => new(size);

    /// <summary>The nearest object of the world with the tag (spec 2633): a pass ring of the belt, the lair station.</summary>
    public static ExistingSpawn Existing(Tag tag) => new(tag);

    /// <summary>An asteroid field of the world that a miner can work (spec 1860).</summary>
    public static FieldSpawn Field(Tag fieldTag, DoodadId fieldPoi) => new(fieldTag, fieldPoi);

    /// <summary>The Ore Tender of the offering station's faction, for the field (spec 1868).</summary>
    public static MinerSpawn Miner(Spawn field, MinerStart start) => new(field, start);
}
