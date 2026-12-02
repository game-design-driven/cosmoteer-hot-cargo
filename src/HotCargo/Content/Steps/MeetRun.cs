using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;
using HotCargo.Missions;
using HotCargo.Content.Escorts;

namespace HotCargo.Content;

/// <summary>
/// Spec 2632: the runtime of <see cref="MeetStep"/> (requirements 1850 to 1855). The live ship flies to the meeting spot and hails
/// (<see cref="EscortMeeting.Step"/>); the shared choice "Ready" of <see cref="EscortHail"/> calls <see cref="Depart"/>, and the step ends.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoMeet")]
internal sealed class MeetRun : StepRun<MeetStep>
{
    [Serialize(Optional = true)] public bool Hailed;
    [Serialize(Optional = true)] public double HailIn;
    [Serialize(Optional = true)] public bool Ready;

    /// <summary>A moving player ship changes the meeting spot a little each tick. The move order follows only past this distance.</summary>
    const float MeetSlack = 150f;

    internal static ObjectiveTargetShip ShipOf(StepContext c, Spawn spawn) =>
        c.Mission.SpawnOf(spawn).Ships.FirstOrDefault() ?? throw new InvalidOperationException($"{c.Step.Name}: the spawn {spawn.Name} has no ship");

    internal ObjectiveTargetShip Ship(StepContext c) => ShipOf(c, Def(c).Ship);

    internal override ObjectiveTargetShip? StepShip(StepContext c) => Ship(c);

    internal override ObjectiveTargetShip? EscortShip(StepContext c) => Ship(c);

    internal override bool Waiting => !Ready;

    internal override Vector2? Tick(StepContext c)
    {
        var target = Ship(c);
        if (Def(c).Gone(c.Mission, c.Game) is { } why)
        {
            c.Mission.Fail(c.Game, why, null);
            return null;
        }
        if (Ready) return target.DetLocation() ?? c.Mission.SpawnOf(Def(c).Ship).Location;
        if (target.TargetShip is not { } ship) return null;
        // The meeting spot keeps the ship near where it spawned (its start, requirement 1855).
        var spot = EscortMeeting.Step(c.Sim, ship, c.Mission.SpawnOf(Def(c).Ship).Location, ref HailIn, ref Hailed, out bool firstHail);
        if (spot is { } to) MoveOrder.To(ship, to, MeetSlack);
        if (firstHail) c.Track.Changed();
        return null;
    }

    /// <summary>Spec 1850: a player answered "Ready". Runs in the shared choice input, on every machine; the next tick ends the step.</summary>
    internal override void Depart(StepContext c, int playerIndex)
    {
        if (Ready) throw new InvalidOperationException($"{c.Step.Name}: the ship is not waiting");
        Ready = true;
        Log.Info($"content meet {c.Step.Name}: ready, answer by player {playerIndex}");
        c.Track.Changed();
    }

    internal override void Lines(StepContext c, List<Objective.DisplayLine> lines) =>
        c.Mission.AddLine(c, lines, Hailed && Def(c).Answer is { } answer ? answer : c.Def.LineText, CompletionState.InProgress);

    /// <summary>Spec 1854: the map marks the waiting ship.</summary>
    internal override Circle? Area(StepContext c) =>
        Ship(c).DetLocation() is { } at ? new Circle(at, MissionArea.TunablesFor(c.Game).EscortMarkerRadius) : null;

    internal override FocusTarget? Focus(StepContext c) => DeliverRun.FocusOn(c, Ship(c));

    internal override double? Measure(StepContext c, string name) => name switch
    {
        "waiting" => Ready ? 0 : 1,
        "hailed" => Hailed ? 1 : 0,
        // Spec 1890: the route from the ship's spawn to the marker whose route starts at the ship.
        "route" => Route(c) is var (from, to) ? from.DistanceTo(to) : -1,
        "danger" => c.Mission.RouteFrom(Def(c).Ship)?.Danger is { } danger ? (int)danger : -1,
        // Spec 36: the route as a share of the nearest gate's distance from the center.
        "route_share" => Route(c) is var (start, end) ? start.DistanceTo(end)
            / Missions.MissionArea.ExistingSpawnTags(c.Sim).GetValueOrDefault(new Cosmoteer.Data.ID<Cosmoteer.Generators.Simulation.SimObjectSpawner>("ftl_gate"))!.Min(g => g.Location.Center.Length) : -1,
        _ => DeliverRun.ShipMeasure(c, Ship(c), name),
    };

    /// <summary>Screenshots and tests: the route of the ship, when a marker's route starts at it (spec 2633).</summary>
    internal override (Vector2 From, Vector2 To)? Route(StepContext c) =>
        c.Mission.RouteFrom(Def(c).Ship) is { } marker ? (c.Mission.SpawnOf(Def(c).Ship).Location, marker.Location) : null;

    /// <summary>Tests (ms_ready): the "Ready" pick as the shared choice input of the acting player, so it works in co-op.</summary>
    internal void PickReady(StepContext c) => c.Game.NetManager.EnqueueInput(EscortHail.Pick(Ship(c).ShipID));

    internal override int Shown(StepContext c) => (Hailed ? 1 : 0) + (Ready ? 2 : 0);

    /// <summary>Tests (ms_step): the players answer "Ready" now.</summary>
    internal override void Finish(StepContext c)
    {
        if (!Ready) Depart(c, 0);
    }
}
