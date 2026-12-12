using System.Diagnostics;
using System.Runtime.CompilerServices;
using Cosmoteer;
using Cosmoteer.Data;
using Halfling.Platforms;
using Halfling.Serialization;
using HarmonyLib;

/// <summary>
/// Boots the real GameApp without a window: Platform.Create returns HeadlessPlatform, then the asset loader runs on this thread.
/// The process must run with the game folder as working directory and with --headless --rootsavepath on its command line,
/// because GameApp and Paths read those from Environment.GetCommandLineArgs.
/// </summary>
static class Boot
{
    public static Harmony Harmony { get; } = new("headless-sim.host");

    /// <summary>Does what HotCargo.Loader does in the game: runs the mod's startup hook from the staged mod folder, before GameApp exists.</summary>
    public static bool HotCargo()
    {
        var args = Environment.GetCommandLineArgs();
        var dll = Path.Combine(args[Array.IndexOf(args, "--rootsavepath") + 1], "Mods", "hot_cargo", "csharp", "HotCargo.dll");
        if (!File.Exists(dll)) return false;
        var hook = System.Reflection.Assembly.LoadFrom(dll).GetType("StartupHook") ?? throw new InvalidOperationException($"no StartupHook in {dll}");
        AccessTools.Method(hook, "Initialize").Invoke(null, null);
        return true;
    }

    public static void App()
    {
        Harmony.Patch(AccessTools.Method(typeof(Platform), nameof(Platform.Create), Type.EmptyTypes),
            prefix: new HarmonyMethod(typeof(Boot), nameof(CreatePlatformPrefix)));
        NativeSeams.Apply(Harmony);
        InputSourcesLock.Apply(Harmony);
        GameApp.InitializePhysicsSettings();
        GameApp.Instance = new GameApp();
        NativeSeams.PlaceholderTextures();
    }

    public const double FrameSeconds = 1.0 / 60;

    /// <summary>
    /// Every clock advances one fixed frame per call instead of the real time that passed. The game then runs as fast as
    /// the CPU allows, and two runs with the same input see the same frame times.
    /// </summary>
    public static void FixedStepClock()
    {
        if (Environment.GetEnvironmentVariable("SIM_JITTER") is { Length: > 0 } seed) s_jitter = new Random(int.Parse(seed));
        Harmony.Patch(AccessTools.Method(typeof(Halfling.Timing.RealTimeClock), nameof(Halfling.Timing.RealTimeClock.AdvanceRealTime)),
            prefix: new HarmonyMethod(typeof(Boot), nameof(AdvanceFixed)));
        Harmony.Patch(AccessTools.Method(typeof(Cosmoteer.Game.GameRoot), nameof(Cosmoteer.Game.GameRoot.JumpToNode)),
            postfix: new HarmonyMethod(typeof(Boot), nameof(TrackJump)));
    }

    /// <summary>The running jumps: the game that jumps and the task of GameRoot.JumpToNode. Main thread only.</summary>
    static readonly List<(Cosmoteer.Game.GameRoot Game, Task Task)> s_jumps = [];

    /// <summary>
    /// GameRoot.JumpToNode loads the new system on a background thread, and a test waits for it in game seconds.
    /// The fixed-step clock runs faster than real time, so a "wait 25" ends before the load does. While a jump runs,
    /// every frame takes at least one frame of real time, like on the PC. Limit: the number of frames that a jump takes
    /// varies from run to run. Revisit if a test needs exact sim values across a jump.
    /// </summary>
    static void TrackJump(Cosmoteer.Game.GameRoot __instance, Task __result) => s_jumps.Add((__instance, __result));

    /// <summary>
    /// True while a jump of the current game (the topmost GameRoot) runs. A test that starts a new game during a jump pushes
    /// it over the old one, and the old game's jump task never ends (its FTL animation waits for frames that the headless
    /// host does not draw). Such a jump does not count, or every later frame of the process sleeps (about 5 times slower).
    /// The old game stays under the new one: popping it during the jump crashes its pending jump continuation.
    /// </summary>
    static bool JumpRunning()
    {
        var current = Halfling.App.Director.States.OfType<Cosmoteer.Game.GameRoot>().FirstOrDefault();
        s_jumps.RemoveAll(j => j.Task.IsCompleted || j.Game != current);
        return s_jumps.Count > 0;
    }

    /// <summary>
    /// SIM_JITTER=&lt;seed&gt;: the frame length varies like on a real machine, from a seeded stream, so a run with the same seed
    /// repeats. With the fixed frame, a sim tick (30 per second) runs every second frame, so a script line always lands at the same
    /// place between two ticks, and a test can lean on that without anyone seeing it. The Windows game draws several hundred frames
    /// per second: many script lines run between two ticks, and a slow frame runs several ticks at once (issue 336: five tests
    /// passed here and failed there). Null: the fixed frame.
    /// </summary>
    static Random? s_jitter;

    /// <summary>Nine of ten frames are short (1/600 to 1/120 s, no tick in most of them). One of ten is slow (1/60 to 1/15 s, up to two ticks).</summary>
    static double FrameLength(Random? jitter)
    {
        if (jitter is null) return FrameSeconds;
        return jitter.Next(10) == 0 ? 1.0 / 60 + jitter.NextDouble() * (1.0 / 15 - 1.0 / 60) : 1.0 / 600 + jitter.NextDouble() * (1.0 / 120 - 1.0 / 600);
    }

    static bool AdvanceFixed(Halfling.Timing.RealTimeClock __instance)
    {
        if (JumpRunning()) Thread.Sleep(TimeSpan.FromSeconds(FrameSeconds));
        __instance.Advance(new Halfling.Timing.Time(FrameLength(s_jitter)));
        return false;
    }

    static bool CreatePlatformPrefix(ref Platform __result)
    {
        __result = new HeadlessPlatform();
        return false;
    }

    /// <summary>Runs the body of Assets.LoaderThread on this thread. Skips the Assets constructor (it builds loading screen widgets).</summary>
    public static Rules Rules()
    {
        var assets = (Assets)RuntimeHelpers.GetUninitializedObject(typeof(Assets));
        // Field initializers that the skipped constructor would run.
        var t = Traverse.Create(assets);
        t.Field("_loadedMods").SetValue(new List<Cosmoteer.Mods.ModInfo>());
        t.Field("<LoadedMods>k__BackingField").SetValue(new Dictionary<Cosmoteer.Multiplayer.ModData, Halfling.IO.AbsolutePath>());
        t.Field("<LoadedGameplayMods>k__BackingField").SetValue(new HashSet<Cosmoteer.Multiplayer.ModData>());
        t.Field("_modLoadErrors").SetValue(new List<(string, string)>());
        assets._pt = new ProgressTracker();
        GameApp.s_assets = assets;
        var sw = Stopwatch.StartNew();
        assets.LoaderThread();
        Out.Line($"rules loaded in {sw.Elapsed.TotalSeconds:0.0} s; mod errors: {assets._modLoadErrors!.Count}");
        foreach (var (id, error) in assets._modLoadErrors) Out.Line($"  mod {id}: {error}");
        return assets.Rules;
    }
}
