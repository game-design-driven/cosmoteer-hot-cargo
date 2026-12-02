namespace HotCargo.Content;

// Spec 2615: typed IDs of game data. Content names them through the class Game; the content check at each game start finds every ID
// in the loaded content and checks it against the rules that the game loaded, so a wrong ID is an error before any run.

/// <summary>A typed ID of game data, from the class Game.</summary>
public interface IGameId
{
    string Value { get; }
}

public readonly record struct DoodadId(string Value) : IGameId;
public readonly record struct Tag(string Value) : IGameId;
public readonly record struct ResourceId(string Value) : IGameId;
public readonly record struct PartId(string Value) : IGameId;
public readonly record struct ShipId(string Value) : IGameId;
public readonly record struct FactionId(string Value) : IGameId;
public readonly record struct NebulaId(string Value) : IGameId;
/// <summary>A tag of built-in ships, for a ship pick (vanilla BuiltinShipTag): combat, trade, and the mod designs' tags.</summary>
public readonly record struct ShipTag(string Value) : IGameId;
/// <summary>A ship AI (vanilla ShipAIRules): Normal, HotCargoHunter, HotCargoMissionShip.</summary>
public readonly record struct ShipAiId(string Value) : IGameId;
/// <summary>A hulk kind of mod/events/hulks.rules: a dark hull with its hold cargo and its messages (spec 1124 to 1127).</summary>
public readonly record struct HulkId(string Value) : IGameId;
/// <summary>A spawn flag of a sector type (vanilla SectorTypeRules.SpawnFlags), for example hc_mining_belt.</summary>
public readonly record struct SpawnFlag(string Value) : IGameId;

/// <summary>
/// Spec 2615: game data by ID, one factory for each kind. The type says what the ID names, so a resource cannot stand where a part
/// belongs; the content check finds each ID in the loaded content and checks it against the loaded rules (vanilla and every mod).
/// </summary>
public static class Game
{
    public static DoodadId Doodad(string id) => new(id);
    public static Tag Tag(string id) => new(id);
    public static ResourceId Resource(string id) => new(id);
    public static PartId Part(string id) => new(id);
    public static ShipId Ship(string id) => new(id);
    public static FactionId Faction(string id) => new(id);
    public static NebulaId Nebula(string id) => new(id);
    public static PageEffect Effect(string id) => new(id);
    public static ShipTag ShipTag(string id) => new(id);

    /// <summary>Ship tags from a tunable (a string list in tunables.rules).</summary>
    public static IReadOnlyList<ShipTag> ShipTags(IEnumerable<string> ids) => [.. ids.Select(ShipTag)];
    public static ShipAiId ShipAi(string id) => new(id);
    public static HulkId Hulk(string id) => new(id);
    public static SpawnFlag SpawnFlag(string id) => new(id);
}
