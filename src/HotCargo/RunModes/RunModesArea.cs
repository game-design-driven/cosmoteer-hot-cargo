using Cosmoteer;
using Cosmoteer.Modes.Career;
using HotCargo.Core;

namespace HotCargo.RunModes;

/// <summary>
/// Entry point of the RunModes area (spec 680 to 689): difficulty pressure, Ironman losses, Strike music and the fame title prototype.
/// Mod.Boot calls Register once at startup.
/// </summary>
public static class RunModesArea
{
    internal static int _winLinesShown; // static-state: autotest diagnostic counter

    public static void Register()
    {
        // Level IDs are checked once the game rules exist; the boot-time check of the defaults runs before that.
        TunablesFile.Validators.Add((t, require) =>
            t.RunModes.Validate(require, GameApp.Assets?.Rules is null ? null : Difficulty.IsVanillaLevel));
        var heatMult = Run.Hooks.HeatMultiplierTerms;
        Run.Hooks.HeatMultiplierTerms = (run, b) =>
        {
            heatMult(run, b);
            b.Times("HeatDifficulty", run.Pressure().HeatRate, Difficulty.LevelNames(run.Mode));
        };
        Run.Hooks.GameStarted += _ => Ironman.Reset();
        Ui.HeatPanel.Created += AttachHeatPanelTip;
        Ui.RunEndUi.IntroExtraLines.Add(IntroLines);
        Ui.RunEndUi.WinExtraLines.Add(WinLines);
        RunModesAutotest.Register();
    }

    /// <summary>Lines for the run intro: the difficulty factors (spec 684) and the Ironman rule (spec 685). Empty when neither applies.</summary>
    public static string IntroLines(Run run)
    {
        string lines = Difficulty.IntroLine(run) is { } d ? $"\n\n{d}" : "";
        return run.Mode.IsIronmanModeEnabled ? $"{lines}\n\n<bad>{Difficulty.Text("IronmanIntro")}</bad>" : lines;
    }

    /// <summary>
    /// Spec 684: the difficulty tooltip on the heat panel, for new and loaded runs, live after a level change.
    /// The panel takes hover input for it (Auto); its labels and bar let input pass to it. The game reads a tooltip's TextProvider
    /// once and then waits for change events, and it opens a tooltip only when that text is not empty. So the text is set each frame.
    /// </summary>
    internal static void AttachHeatPanelTip(Halfling.Gui.Widget panel, CareerGameModeManager mode)
    {
        panel.InputBlockMode = Halfling.Gui.InputBlockMode.Auto;
        panel.BeforeFrameDraw += (_, _) => Errors.Guard("heat panel tooltip", () =>
            panel.ToolTips.Text = Run.Current is { } run && run.Mode == mode ? Difficulty.Tooltip(run) : "");
    }

    /// <summary>Lines for the win screen (spec 685).</summary>
    public static string WinLines(Run run)
    {
        string line = Ironman.WinLine(run);
        if (line.Length > 0) _winLinesShown++;
        return line;
    }
}
