using System.Diagnostics.CodeAnalysis;
using Halfling.Audio;
using Halfling.Audio.Null;
using Halfling.Geometry;
using Halfling.Graphics;
using Halfling.Graphics.Null;
using Halfling.Input;
using Halfling.Input.Null;
using Halfling.IO;
using Halfling.Platforms;
using Halfling.Windows;
using Halfling.Windows.Null;
using HarmonyLib;

/// <summary>
/// Replaces the Windows platform (HalflingPlatformWDX: Direct3D, XAudio2, Win32). Every device is the game's own
/// null device, the same ones that GameApp uses under --headless.
/// </summary>
sealed class HeadlessPlatform : Platform
{
    public override MachineID MachineID { get; } = new(1, 1);

    public override Window CreateWindow(WindowMode windowMode = WindowMode.ResizableWindow, IntVector2 windowedLocation = default,
        IntVector2 windowedSize = default, ScreenMode fullScreenMode = default, bool maximized = false, VSyncMode vSync = VSyncMode.Off,
        AntialiasMode antialiasMode = 0, int adapterIndex = 0, int monitorIndex = 0, string caption = "", string? iconFile = null,
        bool gfxDebug = false, bool autoHighPerfGpu = true, string? featureLevel = null) =>
        new NullWindow(windowMode, windowedLocation, windowedSize, fullScreenMode, maximized, vSync, antialiasMode, adapterIndex, monitorIndex, caption);

    public override GraphicsManager CreateGraphicsManager(Window window) => new NullGraphicsManager(window);
    public override InputManager CreateInputManager(Window window) => new NullInputManager();
    public override AudioManager CreateAudioManager() => new NullAudioManager();

    public override void ShowError(string message, string details, AbsolutePath? logFile = null) =>
        Console.Error.WriteLine($"{message}\n{details}");

    public override SystemInfo GetSystemInfo() =>
        new(System.Runtime.InteropServices.RuntimeInformation.OSDescription, System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString(), Environment.OSVersion.VersionString,
            "", Environment.ProcessorCount, Environment.ProcessorCount, 0, "null", 0, "", null);

    public override string? GetClipboardText() => null;
    public override void SetClipboardText(string text) { }
    public override TextureData? GetClipboardImage() => null;
    public override void SetClipboardImage(TextureData image) { }

    public override bool TryGetSpecialFolder(SpecialFolder specialFolder, [MaybeNullWhen(false)] out AbsolutePath path)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        path = new AbsolutePath(Path.Combine(home, specialFolder.ToString()));
        return true;
    }

    public override string GetDebugText() => nameof(HeadlessPlatform);
}

/// <summary>
/// Startup race: the "Asset Loader" thread registers an input event source (WidgetRules.InitializeDefaults sets the
/// tooltip scroll binding) while the main thread's InputManager.Poll copies the same unlocked list. A copy taken during the add
/// can hold a null entry, and Poll throws a NullReferenceException. The Windows game has the same race; the host runs the
/// loading screen hundreds of frames per second, so it hits the race far more often. This lock makes the copy and the
/// changes of the list take turns. It holds through the event handlers of Poll, so a handler must not wait for another thread
/// that registers an event source (none does: the null input manager presses nothing). Revisit if a deadlock shows in Poll.
/// </summary>
static class InputSourcesLock
{
    static readonly Lock s_lock = new();

    public static void Apply(Harmony harmony)
    {
        var prefix = new HarmonyMethod(typeof(InputSourcesLock), nameof(Enter));
        var finalizer = new HarmonyMethod(typeof(InputSourcesLock), nameof(Exit));
        var manager = typeof(InputManager);
        var writers = manager.GetInterfaceMap(typeof(InputManager.IHiddenMethods)).TargetMethods;
        foreach (var method in writers.Append(AccessTools.Method(manager, nameof(InputManager.Poll))))
            harmony.Patch(method, prefix: prefix, finalizer: finalizer);
    }

    static void Enter() => s_lock.Enter();

    // A void finalizer rethrows the method's exception.
    static void Exit() => s_lock.Exit();
}
