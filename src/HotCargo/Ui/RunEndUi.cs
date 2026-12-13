using Cosmoteer.Game.Gui;
using Cosmoteer.Gui;
using Cosmoteer.Modes.Career;
using Halfling.Gui.Dialogs;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.Ui;

/// <summary>
/// Shows the run intro, and the win or loss UI once per game. Runs from the frame update, never from sim logic.
/// Ux.RunEndPanel on: a win panel, and the loss on the game-over screen (GameOverOwner, CareerInfoPatches.GameOver). Off: plain dialogs.
/// </summary>
public static class RunEndUi
{
    static Run? _shownFor;
    internal static void Reset()
    {
        IntroPending = null;
        _shownFor = null;
        GameOverOwner.Reset();
    }

    /// <summary>Set by the NewRunStarted hook. The intro shows on the next frame, when the HUD exists.</summary>
    internal static Run? IntroPending;

    /// <summary>Extra lines appended to the run intro body (RunModes adds difficulty and Ironman lines).</summary>
    public static readonly List<Func<Run, string>> IntroExtraLines = [];

    /// <summary>Extra lines appended to the win panel / win dialog (RunModes adds Ironman line).</summary>
    public static readonly List<Func<Run, string>> WinExtraLines = [];

    /// <summary>Builds the end screen body for a win or loss. Set by RunRecordArea.</summary>
    public static Func<Run, string> EndScreenBody = run => run.State.EndReason;

    internal static void Update(Run run)
    {
        ShowIntro(run);
        if (run.State.Result == RunResult.Running || _shownFor == run) return;
        _shownFor = run;
        bool panel = run.T.Ux.RunEndPanel;
        // Spec 10: the loss shows on the game-over screen (GameOverOwner). Without the panel, a dialog adds the reason.
        if (run.State.Result == RunResult.Lost)
        {
            if (!panel) _ = OneButtonDialog.Show($"{UxKit.Text("LossTitle")}\n\n{run.State.EndReason}");
        }
        else if (panel)
        {
            string body = Body(run) + $"\n\n<gray>{UxKit.Text("WinContinue")}</gray>" + string.Concat(WinExtraLines.Select(f => f(run)));
            // "End run" leaves to the main menu like the game-over screen's quit, so only the host (or a single player) gets it.
            (string, Action)? end = run.Game.NetManager.IsHost ? (UxKit.Text("WinEndRun"), () => Halfling.App.Director.PopState(run.Game)) : null;
            CenterPanel.Show(run.Game, UxKit.Text("WinTitle"), WidgetRules.Instance.GoodTextColor, body, UxKit.Text("WinButton"),
                width: 760f, primary: end, centerBody: true);
        }
        else
        {
            _ = OneButtonDialog.Show($"{UxKit.Text("WinTitle")}\n\n{run.State.EndReason}\n{UxKit.Format("ScoreFmt", run.State.Score.ToString("N0"), run.State.DeliveredUnits)}\n\n{UxKit.Text("WinContinue")}" + string.Concat(WinExtraLines.Select(f => f(run))));
        }
    }

    /// <summary>
    /// Spec 7, 10: the body of the end screen, the same for a win and a loss: the run's record entry (requirement 1221) as the
    /// result, the reason, the score, its parts and the Past Runs numbers. Every machine reads the same run state, so co-op players see the same.
    /// </summary>
    internal static string Body(Run run) => EndScreenBody(run);

    static void ShowIntro(Run run)
    {
        if (IntroPending != run) return;
        IntroPending = null;
        if (!run.T.Ux.RunIntro) return;
        var t = run.T;
        string body = UxKit.Format("IntroBodyFmt", run.Steps, t.Heat.Stages.Length,
            t.Factions.RelayWatchedHeatCut, t.Factions.RelayClearHeatCut) + string.Concat(IntroExtraLines.Select(f => f(run)));
        // Wider than the win panel, so each rule fits on one line at 1280 x 720.
        CenterPanel.Show(run.Game, UxKit.Text("IntroTitle"), WidgetRules.Instance.FameTextColor, body, UxKit.Text("IntroButton"), width: 760f);
    }

    /// <summary>
    /// Spec 10: one game-over screen. Vanilla CareerGameModeManager.Update opens its GameOverGui when no crew is left and closes it
    /// when crew is back; the mod used to open a second one on a Hot Cargo loss, so two screens stacked. While the run is lost,
    /// this prefix runs that method in its place: it replaces the vanilla screen once with a new one (the GameOverGui constructor
    /// postfixes fill in the loss) and keeps it open while crew lives, because a loss is final. Postfixes on Update still run.
    /// Limit: the prefix repeats the rest of the 0.30.5a method (GameModeManager.Update and the mission cache expiry). Revisit after a game update.
    /// </summary>
    [HarmonyPatch(typeof(CareerGameModeManager), nameof(CareerGameModeManager.Update))]
    static class GameOverOwner
    {
        static Run? _builtFor;
        internal static void Reset() => _builtFor = null;

        static bool Prefix(CareerGameModeManager __instance)
        {
            if (Run.Current is not { } run || run.Mode != __instance || run.State.Result != RunResult.Lost) return true;
            bool done = false;
            Errors.Guard("loss game over", () =>
            {
                __instance._playerBoard?.Update();
                if (_builtFor != run || __instance._gameOverGui is null)
                {
                    __instance._gameOverGui?.Unparent();
                    var gui = new GameOverGui(__instance.Game);
                    __instance.Game.Gui.RootWidget.Children.InsertBelow(__instance.Game.Gui.FloatingWindows, gui);
                    __instance._gameOverGui = gui;
                    _builtFor = run;
                    Log.Info("run end: the loss game-over screen replaced the vanilla one");
                }
                __instance.Missions.ExpireMissionAssociationCaches();
                done = true;
            });
            // A failure leaves the frame to vanilla.
            return !done;
        }
    }

    /// <summary>
    /// Spec 475: the game-over screen comes first. Vanilla puts it below the floating windows, so an open comms window (a carried page,
    /// a hail) sat over it. Comms windows close when it opens; event pages close in the sim (EventRunner.ClosePages).
    /// </summary>
    [HarmonyPatch(typeof(GameOverGui), MethodType.Constructor, typeof(Cosmoteer.Game.GameRoot))]
    static class GameOverFirst
    {
        static void Postfix(Cosmoteer.Game.GameRoot game) => Errors.Guard("game over first", () =>
        {
            var comms = game.Gui.FloatingWindows.GetChainedWidgets(recursive: false).OfType<Cosmoteer.Modes.Career.Comms.CommWindow>().ToList();
            foreach (var w in comms) w.Unparent();
            if (comms.Count > 0) Log.Info($"run end: the game-over screen closed {comms.Count} comms windows");
        });
    }

    /// <summary>
    /// For autotests (spec 475): true when a game-over screen shows, its first active button takes input, and no open floating
    /// window (an event page, a comms window) overlaps that button.
    /// </summary>
    internal static bool GameOverTakesClicks(Cosmoteer.Game.GameRoot game)
    {
        var gui = game.Gui.RootWidget.Children.OfType<GameOverGui>().LastOrDefault();
        var button = gui?.GetChainedWidgets(recursive: true).OfType<Halfling.Gui.Button>().FirstOrDefault(b => b.IsActive && b.IsInputActive);
        if (button is null) return false;
        var b = button.ScreenRect;
        var covers = game.Gui.FloatingWindows.GetChainedWidgets(recursive: false).Where(w => w.IsActive)
            .Where(w => w.ScreenRect is var r && r.X < b.X + b.Width && b.X < r.X + r.Width && r.Y < b.Y + b.Height && b.Y < r.Y + r.Height).ToList();
        if (covers.Count > 0) Log.Info($"run end: windows over the game-over button: {string.Join(", ", covers.Select(w => w.GetType().Name))}");
        return covers.Count == 0;
    }

    /// <summary>Game-over screens on the HUD now. For autotests: the end screen is one window (spec 10).</summary>
    internal static int GameOverScreens(Cosmoteer.Game.GameRoot game) => game.Gui.RootWidget.Children.Count(c => c is GameOverGui);

    /// <summary>
    /// The text of every label of the end screen that shows now: the win panel or the game-over screen. Null when none shows.
    /// For autotests that read what the player sees.
    /// </summary>
    internal static string? ShownText(Run run)
    {
        Halfling.Gui.Widget? screen = run.State.Result switch
        {
            RunResult.Won => CenterPanel.Newest,
            RunResult.Lost => run.Game.Gui.RootWidget.Children.OfType<GameOverGui>().LastOrDefault(),
            _ => null,
        };
        return screen is null ? null : string.Join("\n", screen.GetChainedWidgets(recursive: true).OfType<Halfling.Gui.Label>().Select(l => l.Text));
    }
}
