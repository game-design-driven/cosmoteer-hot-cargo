using Cosmoteer.Localization;
using Cosmoteer.Simulation;
using Halfling;
using Halfling.Input;
using HotCargo.Core;

namespace HotCargo.Tech;

/// <summary>Entry point of the Tech area. Mod.Boot calls Register once at startup, before the game starts.</summary>
public static class TechArea
{
    public static void Register()
    {
        Run.Hooks.CountFleetTech = Vaults.CountFleetTech;
        // Spec 2623: the content effect Tech.
        ContentEffects.GiveTech = (sim, near, units) =>
        {
            int added = Vaults.Add(sim, units);
            if (added < units) HunterGrab.Drop(sim, near, units - added);
            return added;
        };
        Run.Hooks.NewRunStarted += StartingVault.OnNewRun;
        Run.Hooks.NewRunStarted += StartingResearch.OnNewRun;
        Run.Hooks.Tick += LossTimer.OnTick;
        Run.Hooks.Tick += TechDecay.OnTick;
        Run.Hooks.Tick += HunterGrab.OnTick;
        Run.Hooks.Tick += VaultWait.OnTick;
        Run.Hooks.Tick += TechMarkers.MarkDerelicts;
        Run.Hooks.SystemLeaving += LeftBehind.OnSystemLeaving;
        Run.Hooks.SystemEntered += LeftBehind.OnSystemEntered;
        TechMarkers.RegisterHolders(HunterGrab.Holders);
        DebugKeys.Extra += OnDebugKeys;
        TechAutotest.Register();
        VaultDesigns.Register();
    }

    /// <summary>Spec 56: F11 adds one tech unit to a vault, Shift+F11 removes one.</summary>
    static void OnDebugKeys(Run run)
    {
        var kb = App.Keyboard;
        if (kb.HotkeyPressed(ViKey.F11)) Log.Info($"debug: added {Vaults.Add(run.Game.Sim, 1)} tech");
        if (kb.HotkeyPressed(ViKey.Shift, ViKey.F11)) Log.Info($"debug: removed {Vaults.Remove(run.Game.Sim, 1)} tech");
    }
}
