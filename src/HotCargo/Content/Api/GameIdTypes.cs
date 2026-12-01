namespace HotCargo.Content;

// Spec 2615: typed IDs of game data. Content gets them only from the class Game that the game builds from its loaded rules at each compile, so a wrong ID does not
// compile. The content rules refuse a call to GameId outside the generated file (spec 2653).

public readonly record struct DoodadId(string Value);
public readonly record struct Tag(string Value);
public readonly record struct ResourceId(string Value);
public readonly record struct PartId(string Value);
public readonly record struct ShipId(string Value);
public readonly record struct FactionId(string Value);
public readonly record struct NebulaId(string Value);
/// <summary>A tag of built-in ships, for a ship pick (vanilla BuiltinShipTag): combat, trade, and the mod designs' tags.</summary>
public readonly record struct ShipTag(string Value);
/// <summary>A ship AI (vanilla ShipAIRules): Normal, HotCargoHunter, HotCargoMissionShip.</summary>
public readonly record struct ShipAiId(string Value);
/// <summary>A hulk kind of mod/events/hulks.rules: a dark hull with its hold cargo and its messages (spec 1124 to 1127).</summary>
public readonly record struct HulkId(string Value);

/// <summary>Only the generated game IDs call these. The content rules refuse them in content files.</summary>
public static class GameId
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
    public static ShipAiId ShipAi(string id) => new(id);
    public static HulkId Hulk(string id) => new(id);
}
