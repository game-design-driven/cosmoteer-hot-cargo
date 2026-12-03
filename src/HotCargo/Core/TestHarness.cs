using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;

namespace HotCargo.Core;

/// <summary>
/// Runtime bridge between HotCargo.dll and the optional HotCargo.Dev.dll test harness.
/// When HotCargo.Dev.dll is absent (player installs), every flag stays false and every hook is null.
/// </summary>
public static class TestHarness
{
    /// <summary>True when this game instance runs an autotest script.</summary>
    public static bool Active; // static-state: set by HotCargo.Dev when an autotest script loads

    /// <summary>True while autotest godmode is on (blocks run loss).</summary>
    public static bool GodMode; // static-state: set by HotCargo.Dev godmode command

    /// <summary>True when a co-op autotest forced a desync on purpose to test resync.</summary>
    public static bool ExpectResync; // static-state: set by HotCargo.Dev resync test command

    /// <summary>True when the autotest script contains "# missions: random".</summary>
    public static bool RandomMissions; // static-state: set by HotCargo.Dev from autotest script header

    /// <summary>Set by scav_alone in autotests: the only ship allowed to scavenge. Null: all eligible ships may.</summary>
    public static ObjectID? ScavengeAloneShipId; // static-state: set by HotCargo.Dev scav_alone command

    /// <summary>Spec 1700: single-player autotests suppress random Hot Cargo board missions unless "# missions: random" is set.</summary>
    public static bool MissionsOff(GameRoot? game) => Active && !RandomMissions && game?.NetManager.IsMultiplayer != true;

    /// <summary>Invokes a registered autotest command by name. Wired by HotCargo.Dev.</summary>
    public static Action<string, string>? CommandRunner; // static-state: wired once by HotCargo.Dev.DevBootstrap

    /// <summary>Runs a registered autotest command by name (for StepRun test helpers).</summary>
    public static void RunCommand(string name, string arg) =>
        (CommandRunner ?? throw new InvalidOperationException($"autotest command '{name}' unavailable without HotCargo.Dev"))(name, arg);

    /// <summary>Pauses the autotest script for game seconds. Wired by HotCargo.Dev.</summary>
    public static Action<double>? WaitHook; // static-state: wired once by HotCargo.Dev.DevBootstrap

    /// <summary>Pauses the autotest script when HotCargo.Dev is loaded; no-op otherwise.</summary>
    public static void Wait(double seconds) => WaitHook?.Invoke(seconds);

    /// <summary>
    /// Optional hook called when BaseMPManager.OnOutOfSyncRpc detects a desync.
    /// Returns true if handled as an expected test resync; otherwise writes test diagnostics and returns false.
    /// </summary>
    public static Func<BaseMPManager, bool>? OnDesync; // static-state: wired once by HotCargo.Dev.DevBootstrap

    /// <summary>Returns the current co-op test game counter for desync logging (0 outside tests).</summary>
    public static Func<int>? MpGameNumber; // static-state: wired once by HotCargo.Dev.DevBootstrap
}
