using Cosmoteer.Data;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Simulation;
using HotCargo.Ai;
using HotCargo.Core;
using HotCargo.Tech;

namespace HotCargo.Hunters;

/// <summary>
/// Spec 413: the Hot Cargo facts and values that ship tactics read (<see cref="ToolkitHooks.Facts"/>). One class for tech, hunters, calls
/// and heat, in this area because it already uses Tech and Ai. Sim state only.
/// </summary>
sealed class RunFacts : IRunFacts
{
    static Run Current => Run.Current ?? throw new InvalidOperationException("the run facts need a run");

    public ID<ResourceRules> TechId => Vaults.TechId;

    public bool IsVault(PartRules part) => part.ID == Vaults.VaultId;

    public IEnumerable<Part> VaultParts(Ship ship) => Vaults.VaultParts(ship);

    public bool HoldsTech(Ship ship) => Current.State.Tech.HunterHeld.Any(h => h.Ship == ship.UniqueID && h.Units > 0);

    public bool CallsForHelp(Ship ship) => ship.AI?.GetStrategyModule<CallStrategy>() is { Calling: true };

    public bool HuntersInSystem(SimRoot sim) => HunterSpawner.Hunters(sim).Any();

    public bool LossTimerRunning => LossTimer.IsRunning(Current);

    public int HeatStages => Current.T.Heat.Stages.Length;

    public int HeatStage => Current.State.StagesStarted;

    public double? SecondsToStrikeWave => Current.SecondsToStrikeWave;
}
