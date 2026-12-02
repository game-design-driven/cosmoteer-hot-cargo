using Cosmoteer.Game;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation.Doodads;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;
using HotCargo.Missions;

namespace HotCargo.Content;

/// <summary>Spec 135, 2632: the runtime of <see cref="TakeStep"/> (Repossession).</summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoTake")]
internal sealed class TakeRun : StepRun<TakeStep>
{
    /// <summary>The map circle around the ship while the step runs.</summary>
    const float AreaRadius = 1500f;

    ObjectiveTargetShip Target(StepContext c) => MeetRun.ShipOf(c, Def(c).Target);

    /// <summary>The ship to take, from the start: vanilla clears the spawn's ship ID when the players claim the wreck.</summary>
    [Serialize] public ObjectID ShipId { get; private set; }

    /// <summary>The hull is no longer in the mission's system, live or in stasis (checked only while that system is open).</summary>
    internal bool Gone(ContentObjective mission, GameRoot game) =>
        game.Sim is { } sim && sim.NodeId().Equals(mission.NodeId) && sim.Ships[ShipId] is null && sim.Stasis[ShipId] is null;

    IEnumerable<ObjectID> AreaMarkers(StepContext c) => Def(c).Area is { } area ? c.Mission.SpawnOf(area).Markers : [];

    internal override void Start(StepContext c)
    {
        ShipId = Target(c).ShipID;
        foreach (var id in AreaMarkers(c))
            if (c.Sim.Doodads[id] is POIDoodad poi) poi.IsUndiscovered = false;
    }

    internal override Vector2? Tick(StepContext c)
    {
        if (Def(c).Gone(c.Mission, c.Game) is { } why)
        {
            Log.Info($"content take {c.Step.Name}: the ship is gone");
            c.Mission.Fail(c.Game, why, null, targetLost: true);
            return null;
        }
        if (((CareerSimModeManager)c.Sim.Mode).SurrenderedAIs.Contains(ShipId))
        {
            Log.Info($"content take {c.Step.Name}: {Target(c).GetPlainTargetName(c.Sim)} surrendered");
            return Where(c);
        }
        if (c.Sim.Ships[ShipId] is { IsHumanPlayerShip: true } ship)
        {
            Log.Info($"content take {c.Step.Name}: {ship.Metadata.PlainShipName} now belongs to player {ship.Metadata.PlayerIndex}");
            return ship.DetWorldCenter;
        }
        return null;
    }

    internal override ObjectiveTargetShip? StepShip(StepContext c) => Target(c);

    internal override Vector2? Where(StepContext c) => Target(c).DetLocation() ?? c.Mission.SpawnOf(Def(c).Target).Location;

    internal override Circle? Area(StepContext c) => Where(c) is { } at ? new Circle(at, AreaRadius) : null;

    /// <summary>Spec 2292: the ship on radar, else its area marker, else its place (also in stasis).</summary>
    internal override FocusTarget? Focus(StepContext c)
    {
        var target = Target(c);
        return new(c.Mission.NodeId, target.TargetShip, AreaMarkers(c).Select(id => (ObjectID?)id).FirstOrDefault(), Where(c));
    }

    /// <summary>Tests (ms_step): the ship surrenders.</summary>
    internal override void Finish(StepContext c) => ((CareerSimModeManager)c.Sim.Mode).SurrenderedAIs.Add(ShipId);

    internal override double? Measure(StepContext c, string name) => name switch
    {
        "hostile" => c.Sim.Ships[Target(c).ShipID] is { } s && c.Sim.Mode.AreEnemies(s.Metadata.PlayerIndex, c.Game.HumanPlayersIndexes[0]) ? 1 : 0,
        _ => DeliverRun.ShipMeasure(c, Target(c), name),
    };
}
