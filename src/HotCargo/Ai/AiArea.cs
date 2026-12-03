using Halfling;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.Ai;

/// <summary>Enemy AI behaviors (spec 193-202) and personalities (spec 360-369).</summary>
public static class AiArea
{
    // TacticsLog event names. Each one is an autotest field "ai_<name>" that counts the events.
    public const string Flee = "flee", FleeStay = "flee_stay", FleeEnd = "flee_end", FleeJump = "flee_jump";
    public const string CallStart = "call_start", CallComplete = "call_complete", CallInterrupt = "call_interrupt";
    public const string CallBlocked = "call_blocked", CallAssist = "call_assist", CallIntercept = "call_intercept";
    public const string Regroup = "regroup", RegroupEnd = "regroup_end";
    public const string PersonalityEvent = "personality";
    public const string KiteRead = "kite_read", KiteEnd = "kite_end", Anvil = "anvil", CloudHold = "cloud_hold";

    internal static readonly string[] EventNames =
        [Flee, FleeStay, FleeEnd, FleeJump, CallStart, CallComplete, CallInterrupt, CallBlocked, CallAssist, CallIntercept, Regroup, RegroupEnd, PersonalityEvent,
         KiteRead, KiteEnd, Anvil, AiLearn.ReportEvent, AiLearn.PreparedEvent, CloudHold];

    public static void Register()
    {
        Run.Hooks.GameStarted += _ => CounterKiteTactic.Reset();
        // Spec 1923: reports age with each jump.
        Run.Hooks.SystemEntered += (run, _) => Errors.Guard("ai reports", () => AiLearn.OnSystemEntered(run));
        AiAutotest.Register();
    }

    /// <summary>App.Director does not exist yet when Register runs, so the overlay hook starts at the first title screen.</summary>
    [HarmonyPatch(typeof(Cosmoteer.Gui.TitleScreen), MethodType.Constructor)]
    static class FrameHook
    {
        static bool _started; // static-state: one-time TitleScreen hook install guard

        static void Postfix()
        {
            if (_started) return;
            _started = true;
            App.Director.FrameEnded += (_, _) =>
            {
                if (Run.Current is { } run) Errors.Guard("ai overlay hook", () => AiOverlay.Update(run));
            };
        }
    }
}
