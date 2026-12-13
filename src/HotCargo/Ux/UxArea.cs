using Halfling;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Ui;

namespace HotCargo.Ux;

/// <summary>Entry point of the UX area. Mod.Boot calls Register once at startup, before the game starts.</summary>
public static class UxArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) =>
            require(t.Ux.CommsMaxScreenShare is >= 0.2f and <= 1, "Ux.CommsMaxScreenShare must be 0.2 to 1"));
        // A loaded game can reuse ship IDs. Drop old panels, map nodes and local hail choices.
        Run.Hooks.GameStarted += _ =>
        {
            RunEndUi.Reset();
            CenterPanel.Reset();
            UxKit.Reset();
            CommsHail.Reset();
        };
        Run.Hooks.NewRunStarted += run => RunEndUi.IntroPending = run;
        HeatPanel.ExtraLines.Add(JumpWarnings.StrandedLine);
        Run.Hooks.Frame += run => UxKit.Guard("tech watch", () => TechWatch.OnFrame(run));
    }

    /// <summary>App.Director does not exist yet when Register runs, so frame hooks start at the first title screen.</summary>
    [HarmonyPatch(typeof(Cosmoteer.Gui.TitleScreen), MethodType.Constructor)]
    static class FrameHooks
    {
        static bool _started;

        static void Postfix()
        {
            if (_started) return;
            _started = true;
            App.Director.FrameEnded += (_, _) =>
            {
                UxKit.Guard("ship alerts", ShipAlerts.OnFrame);
                if (Run.Current is { } run) UxKit.Guard("markers", () => Markers.Update(run));
                if (Run.Current is { } pingRun) UxKit.Guard("pings", () => Ping.OnFrame(pingRun));
                if (App.Director.States.OfType<Cosmoteer.Game.GameRoot>().FirstOrDefault() is not { } game) return;
                UxKit.Guard("damage pings", () => DamagePings.OnFrame(game));
                UxKit.Guard("low supplies", () => LowSupplies.OnFrame(game));
                UxKit.Guard("jump warnings", () => JumpWarnings.OnFrame(game));
                UxKit.Guard("payment hint", () => PaymentHint.OnFrame(game));
                UxKit.Guard("dialogue keys", () => DialogueKeys.OnFrame(game));
            };
        }
    }
}
