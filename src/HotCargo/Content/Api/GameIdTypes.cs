namespace HotCargo.Content;

// Spec 2615: typed IDs of game data. Content gets them only from the class Game that the game builds from its loaded rules at each compile, so a wrong ID does not
// compile. The content rules refuse a new game ID, and a game ID changed with `with`, outside that class (spec 2653).

/// <summary>A typed ID of game data. Only the class Game creates one.</summary>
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
