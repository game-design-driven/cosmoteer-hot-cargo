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
        TunablesFile.Validators.Add((t, require) =>
        {
            require(t.Tech.TechShipFraction > 0, "Tech.TechShipFraction must be above 0");
            require(t.Tech.TechShipFractionPerGameHour >= 0 && t.Tech.TechShipFractionPer100Notoriety >= 0, "Tech value growth must not be negative: the value only goes up (spec 19)");
            require(t.Tech.BuyBackFactor >= 1, "Tech.BuyBackFactor must be 1 or more, or players can sell and buy back for profit");
        });
        Run.Hooks.CountFleetTech = Vaults.CountFleetTech;
        Ui.Overlay.TechValue = static run => run.TechValue();
        Ui.HeatPanel.TechDisplay = TechPanel.Display;
        // Spec 2623: the content effect TechCrate.
        ContentEffects.DropTech = HunterGrab.Drop;
        Run.Hooks.GameStarted += _ =>
        {
            LeftBehind.Reset();
            TechDecay.Reset();
            VaultDropPatch.Reset();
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
