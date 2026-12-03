using Cosmoteer.Game;
using Cosmoteer.Game.Gui;
using Cosmoteer.Localization;
using Halfling;
using Halfling.Gui;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.TunablesMenu;

/// <summary>The "Hot Cargo settings" button in the escape menu (spec 500 to 506).</summary>
public static class TunablesMenuArea
{
    public static void Register()
    {
        // A stale entry is a bug that the tests must catch, but it must not stop the game from starting.
        Errors.Guard("tunables timing", TunableTiming.Check);
        Run.Hooks.Frame += TuneRequest.Poll;
        TunablesMenuAutotest.Register();
    }

    /// <summary>Opens the window over the escape menu, as the button does.</summary>
    internal static void OpenDialog(Run run) => App.Director.PushState(new TunablesDialog(run));
}

/// <summary>Adds the Hot Cargo settings button under the game's Settings button in the escape menu, while a Hot Cargo run is active.</summary>
[HarmonyPatch(typeof(GameMenu), MethodType.Constructor, typeof(GameRoot))]
static class GameMenuPatch
{
    static void Postfix(GameMenu __instance, GameRoot game) => Errors.Guard("tunables menu button", () =>
    {
        if (Run.Current is not { } run || run.Game != game) return;
        string settings = Strings.GetText("GameMenu/Settings");
        var settingsButton = __instance.RootWidget.GetChainedWidgets(recursive: true).OfType<Button>().FirstOrDefault(b => b.Text == settings)
            ?? throw new InvalidOperationException("the escape menu has no Settings button");
        if (settingsButton.Parent?.Widget is not LayoutBox column) throw new InvalidOperationException("the Settings button is not in a layout box");
        var button = new Button
        {
            Height = settingsButton.Height,
            Text = Strings.GetText("HotCargoTunablesMenu/Button"),
        };
        button.ToolTips.Text = Strings.GetText("HotCargoTunablesMenu/ButtonTip");
        button.Clicked += (_, _) => Errors.Guard("tunables menu open", () => TunablesMenuArea.OpenDialog(run));
        column.Children.Insert(column.Children.IndexOf(settingsButton) + 1, button);
    });
}
