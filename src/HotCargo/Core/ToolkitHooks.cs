using Cosmoteer.Data;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Simulation;

namespace HotCargo.Core;

/// <summary>
/// What the ship tools (Cut, Weld, ShipAi, Autonomy) ask the rest of Hot Cargo (spec 17, Rules). The areas set these in Register, so the
/// tools use no other area. Without them the tools know no tech, heat or hunters. Each one reads sim state only: the tools ask in sim
/// ticks, and every co-op machine must get the same answer.
/// </summary>
public static class ToolkitHooks
{
    /// <summary>Spec 413: the Hot Cargo facts and values of the ship tactics. Set by the Hunters area.</summary>
    public static IRunFacts? Facts; // static-state: process-lifetime hook set once in Register

    /// <summary>Spec 2482: ships that are never a weld target. The Events area adds the relic ship.</summary>
    public static readonly List<Func<Ship, bool>> ProtectedShips = [];

    /// <summary>Spec 1062, 1068: resources that the cargo lists and the loot filter leave out. The Tech area adds stolen tech.</summary>
    public static readonly List<ID<ResourceRules>> ExcludedCargo = [];

    /// <summary>Spec 657, 1083: the station refuses the ship. Arguments: the ship, the live station. Set by the Factions area.</summary>
    public static Func<Ship, Ship, bool> StationRefuses = (_, _) => false;
}

/// <summary>Spec 413: what the ship tactics read about tech, hunters and heat in the current run.</summary>
public interface IRunFacts
{
    ID<ResourceRules> TechId { get; }

    bool IsVault(PartRules part);

    /// <summary>The built vaults of a ship, in part order.</summary>
    IEnumerable<Part> VaultParts(Ship ship);

    /// <summary>The ship holds tech that it took from a crate.</summary>
    bool HoldsTech(Ship ship);

    /// <summary>The ship's call for help runs.</summary>
    bool CallsForHelp(Ship ship);

    bool HuntersInSystem(SimRoot sim);

    bool LossTimerRunning { get; }

    /// <summary>The number of heat stages of the run.</summary>
    int HeatStages { get; }

    /// <summary>The heat stages that started.</summary>
    int HeatStage { get; }

    /// <summary>Game seconds until the next Strike wave, or null when none is due.</summary>
    double? SecondsToStrikeWave { get; }
}
