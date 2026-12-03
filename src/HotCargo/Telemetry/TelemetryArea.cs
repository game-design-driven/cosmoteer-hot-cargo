using Halfling;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.Telemetry;

/// <summary>
/// Entry point of the telemetry area (TELEMETRY.md). It records each game session to a JSONL file in the mod's telemetry folder.
/// It hooks in from outside: Run.Hooks, game EventHub events and read-only Harmony patches in this folder.
/// </summary>
public static class TelemetryArea
{
    static bool _frameHooked, _traceInstalled;

    /// <summary>A name for the sessions of this process, for example the autotest script. In the session.start header.</summary>
    internal static string Label = "";

    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) => t.Telemetry.Validate(require));
        Run.Hooks.NewRunStarted += _ => Session.NewRunPending = true;
        Run.Hooks.StageStarted += Session.OnStageStarted;
        Run.Hooks.StrikeWave += Session.OnStrikeWave;
        Run.Hooks.SystemEntered += Session.OnSystemEntered;
        Events.EventRunner.OutcomeChosen += Session.OnOutcomeChosen;
        DiplomacyTelemetry.Register();
        PlaytestNotes.Register();
        Log.Written += OnLogWritten;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Errors.Guard("telemetry process exit", () => Session.End("process_exit"));
        TelemetryAutotest.Register();
    }

    /// <summary>Runs once per session start, on the main thread or a game build thread. Hooks what needs a running game.</summary>
    internal static void OnSessionStarted(Run run)
    {
        if (!_traceInstalled)
        {
            _traceInstalled = true;
            Errors.Guard("telemetry trace", () => Trace.Install(new Harmony(Mod.HarmonyId + ".telemetry"), run.T.Telemetry.TraceMethods));
        }
        if (!_frameHooked)
        {
            _frameHooked = true;
            Run.OnNextFrame(() => App.Director.FrameEnded += Perf.OnFrameEnded);
        }
    }

    static void OnLogWritten(string level, string message)
    {
        if (!Tele.On(Cat.Log)) return;
        Tele.Emit(Cat.Log, "log", (level, message), static (w, a) =>
        {
            w.WriteString("level", a.level);
            // Spec 1585: no user folder or Steam ID in the telemetry files.
            w.WriteString("msg", TelemetryModel.Scrub(a.message));
        });
    }

    /// <summary>
    /// Telemetry time on game threads in percent of the real time of the session. At a steady frame rate this is the share of the frame time
    /// (target: well below 1 %). Headless test games draw no frames, so their frame times are no measure.
    /// </summary>
    internal static double OverheadPct() =>
        Session.Current is { RealSeconds: > 0 } s ? Stats.Ms(Interlocked.Read(ref Stats.OverheadTicks)) * 100 / (s.RealSeconds * 1000) : 0;
}
