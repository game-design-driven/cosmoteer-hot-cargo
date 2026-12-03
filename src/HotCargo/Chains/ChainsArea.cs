using HotCargo.Core;
using HotCargo.Events;

namespace HotCargo.Chains;

/// <summary>
/// Entry point of the Chains area: one story chain per trade or military station (CHAINS.md).
/// Content: the chains, their pages and their stage missions in mod/content/Chains (spec 77).
/// </summary>
public static class ChainsArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) =>
            require(t.Chains.MaxNewChainsPerSystem >= 0, "Chains.MaxNewChainsPerSystem must not be negative"));
        Run.Hooks.IsChainMission = m => m.Rewards.Any(r => r is ChainStageReward);
        Run.Hooks.GameStarted += ChainRunner.OnGameStarted;
        Run.Hooks.Tick += ChainRunner.OnTick;
        Run.Hooks.SystemEntered += ChainRunner.OnSystemEntered;
        EventRunner.OutcomeChosen += ChainRunner.OnOutcomeChosen;
        ChainsAutotest.Register();
    }
}
