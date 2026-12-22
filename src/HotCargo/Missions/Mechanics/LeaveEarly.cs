using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Cosmoteer.Simulation;
using Halfling.Gui.Dialogs;
using Halfling.Network;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Missions.Mechanics;

/// <summary>Spec 141: an objective that the players can end early for a share of the pay (Outpost Siege, Claim Jumpers, Listening Post).</summary>
internal interface ILeaveEarly
{
    Mission? Mission { get; }
    /// <summary>The share of the pay that leaving now keeps. 0 while leaving is not open.</summary>
    float EarnedFraction(GameRoot game);
    /// <summary>The money factor on top of the share (Listening Post intensive scans), else 1.</summary>
    float PayFactor { get; }
    /// <summary>Ends the objective with its share. Runs from <see cref="LeaveEarlyInput"/> on every machine; checks the state again.</summary>
    void Leave(SimRoot sim, int playerIndex);
}

/// <summary>
/// Spec 141: leave early is a decision, never a single click. The objective line says what the players get; a click on it opens the
/// vanilla two-button dialog (as vanilla Abandon Mission does) with the exact pay. Only its confirm button sends the MP input.
/// </summary>
internal static class LeaveEarly
{
    /// <summary>The money rewards of the mission × fraction, rounded like the rewards.</summary>
    internal static int Money(Mission m, float fraction) =>
        m.Rewards.OfType<MoneyReward>().Sum(r => MissionModel.ScaleReward(r.Money, fraction, 100));

    /// <summary>The fame rewards of the mission × fraction, rounded like the rewards.</summary>
    internal static int Fame(Mission m, float fraction) =>
        m.Rewards.OfType<FameReward>().Sum(r => MissionModel.ScaleReward(r.Fame, fraction, 1));

    /// <summary>
    /// Sets the mission's money rewards to fraction × payFactor and its fame rewards to fraction. The rewards pay later through
    /// ReceiveRewards, as usual. Sim only.
    /// </summary>
    internal static void Settle(Mission m, float fraction, float payFactor)
    {
        foreach (Reward r in m.Rewards)
            switch (r)
            {
                case MoneyReward money: money.Money = MissionModel.ScaleReward(money.Money, fraction * payFactor, 100); break;
                case FameReward fame: fame.Fame = MissionModel.ScaleReward(fame.Fame, fraction, 1); break;
            }
    }

    /// <summary>The leave line, or null while leaving is not open. A click opens the confirm dialog (UI only).</summary>
    internal static Objective.DisplayLine? Line(ILeaveEarly o, GameRoot game)
    {
        if (o.Mission is not { } m) return null;
        float earned = o.EarnedFraction(game);
        if (earned <= 0f) return null;
        return new Objective.DisplayLine
        {
            Text = Strings.KeyStringFmt("HotCargoMechanics/LeaveLineFmt", Money(m, earned * o.PayFactor), Money(m, o.PayFactor)),
            State = CompletionState.InProgress,
            CanFocus = _ => true,
            OnFocused = g => Errors.Guard("leave early confirm", () => _ = Confirm(g, o)),
        };
    }

    /// <summary>Test only: confirm dialogs opened by the leave line in this game session.</summary>
    internal static int DialogsShown { get; private set; } // static-state: autotest diagnostic counter

    /// <summary>The dialog text of the open leave dialog, for the test. Null when none is open.</summary>
    internal static string? OpenDialogText { get; private set; } // static-state: autotest diagnostic dialog text

    static async Task Confirm(GameRoot game, ILeaveEarly o)
    {
        if (o.Mission is not { } m) return;
        float earned = o.EarnedFraction(game);
        if (earned <= 0f) return;
        string text = Strings.FormatText("HotCargoMechanics/LeaveConfirmFmt", m.Name,
            Money(m, earned * o.PayFactor), Money(m, o.PayFactor), Fame(m, earned), Fame(m, 1f));
        DialogsShown++;
        OpenDialogText = text;
        try
        {
            var answer = await TwoButtonDialog.Show(text, Strings.GetText("HotCargoMechanics/LeaveConfirmYes"), Strings.GetText("HotCargoMechanics/LeaveConfirmNo"));
            if (answer != TwoButtonDialog.DialogResponse.Option1) return;
            Log.Info($"leave early: confirmed for {m.MetatypeID} {m.MissionID}");
            game.NetManager.EnqueueInput(new LeaveEarlyInput(m.MissionID));
        }
        finally { OpenDialogText = null; }
    }
}

/// <summary>Spec 141: the confirmed leave of an objective, found by mission ID. Runs in lockstep on every client.</summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoLeaveEarly")]
internal sealed class LeaveEarlyInput : MPInput
{
    [Serialize] public ObjectID MissionID { get; private set; }

    public LeaveEarlyInput(ObjectID missionId) => MissionID = missionId;

    LeaveEarlyInput() { }

    public override void Execute(GameRoot game, int playerIndex, MessengerID playerID, bool force = false) => Errors.Guard("leave early", () =>
    {
        if (game.Sim is not { } sim || game.Mode is not CareerGameModeManager mode) return;
        if (mode.Missions.FirstOrDefault(m => m.MissionID.Equals(MissionID)) is not { } mission) return;
        var found = new List<Objective>();
        mission.GetObjectives(found);
        foreach (var o in found.OfType<ILeaveEarly>()) o.Leave(sim, playerIndex);
    });
}

[HarmonyLib.HarmonyPatch(typeof(CareerGameModeManager), nameof(CareerGameModeManager.AllowMPInput))]
static class AllowLeaveEarlyPatch
{
    static void Postfix(MPInput mpInput, ref bool __result)
    {
        if (mpInput is LeaveEarlyInput) __result = true;
    }
}
