using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Halfling.Network;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2637: a click on an order line of a content step. It names the mission, the track, the step index and the order, so a late or
/// double click after the step changed does nothing. It runs in lockstep on every machine.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoStepOrder")]
internal sealed class ContentOrderInput : MPInput
{
    [Serialize] public ObjectID MissionID { get; private set; }
    [Serialize] public int Track { get; private set; }
    [Serialize] public int StepIndex { get; private set; }
    [Serialize] public int Order { get; private set; }

    ContentOrderInput(ObjectID missionId, int track, int stepIndex, int order)
    {
        MissionID = missionId;
        Track = track;
        StepIndex = stepIndex;
        Order = order;
    }

    ContentOrderInput() { }

    /// <summary>Sends the order of the track's running step, as a click does. UI and tests.</summary>
    internal static void Send(GameRoot game, Cosmoteer.Modes.Career.Missions.Mission mission, ContentSteps track, int order) =>
        game.NetManager.EnqueueInput(new ContentOrderInput(mission.MissionID, track.Track, track.StepIndex, order));

    public override void Execute(GameRoot game, int playerIndex, MessengerID playerID, bool force = false) => Errors.Guard("content order", () =>
    {
        if (game.Sim is not { } sim || game.Mode is not CareerGameModeManager mode) return;
        if (mode.Missions.FirstOrDefault(m => m.MissionID.Equals(MissionID)) is not { } mission) return;
        var found = new List<Objective>();
        mission.GetObjectives(found);
        foreach (var o in found.OfType<ContentObjective>()) o.RunOrder(sim, Track, StepIndex, Order, playerIndex);
    });
}

[HarmonyLib.HarmonyPatch(typeof(CareerGameModeManager), nameof(CareerGameModeManager.AllowMPInput))]
static class AllowContentOrderPatch
{
    static void Postfix(MPInput mpInput, ref bool __result)
    {
        if (mpInput is ContentOrderInput) __result = true;
    }
}
