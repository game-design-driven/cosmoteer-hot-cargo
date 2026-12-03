using Cosmoteer.Game;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Content.Escorts;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2431 to 2433: the runtime of <see cref="DefendStep"/> (the Mayday). The ship follows the nearest player ship, and the red warning
/// ring follows the ship. The step completes when every attacker is dead; a trigger row spawns them after the first tick.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoDefend")]
internal sealed class DefendRun : StepRun<DefendStep>
{
    /// <summary>The red ring on the ship (spec 2433).</summary>
    [Serialize(Optional = true)] public ObjectID? RingId;

    static ObjectiveTargetShip Ship(StepContext c) => MeetRun.ShipOf(c, Def(c).Ship);

    static ContentObjective.SpawnState? Attackers(StepContext c) => c.Mission.Spawn(Def(c).Attackers);

    internal override Vector2? Tick(StepContext c)
    {
        var target = Ship(c);
        if (Def(c).Gone(c.Mission, c.Game) is { } why)
        {
            c.Mission.Fail(c.Game, why, null, targetLost: true);
            return null;
        }
        RingId = EscortGuard.WarningRing(c.Sim, RingId, target.DetLocation());
        if (Attackers(c) is not { Ships.Count: > 0 } attackers) return null;
        if (!attackers.Ships.Any(a => a.IsAlive)) return target.DetLocation() ?? c.Mission.SpawnOf(Def(c).Ship).Location;
        if (target.TargetShip is { } ship) LeadRun.Follow(c, ship);
        return null;
    }

    internal override IEnumerable<ObjectID> Markers => RingId is { } id ? [id] : [];

    internal override ObjectiveTargetShip? StepShip(StepContext c) => Ship(c);

    /// <summary>Spec 2433: the map marks the ship; the trigger rows run there.</summary>
    internal override Circle? Area(StepContext c) =>
        Ship(c).DetLocation() is { } at ? new Circle(at, Missions.MissionArea.TunablesFor(c.Game).EscortMarkerRadius) : null;

    internal override Missions.FocusTarget? Focus(StepContext c) => DeliverRun.FocusOn(c, Ship(c));

    internal override bool Guards(StepContext c) => true;

    /// <summary>Tests (ms_step): every attacker goes, live or in stasis.</summary>
    internal override void Finish(StepContext c)
    {
        foreach (var a in Attackers(c)?.Ships ?? [])
        {
            if (c.Sim.Ships[a.ShipID] is { } ship) c.Sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
            else if (c.Sim.Stasis[a.ShipID] is { } stasis) c.Sim.Stasis.RemoveStasisSpawner(stasis);
        }
    }

    internal override double? Measure(StepContext c, string name) => name switch
    {
        "left" => Attackers(c)?.Ships.Count(a => a.IsAlive) ?? 0,
        "hull" => Ship(c).TargetShip is { } hull ? ContentObjective.HullPercent(hull) : -1,
        "ring" => RingId is { } id && c.Sim.Doodads[id] is not null ? 1 : 0,
        // Live attackers whose attack order targets the ship.
        "on_ship" => Ship(c).TargetShip is { } ship
            ? Attackers(c)?.Ships.Count(a => a.TargetShip?.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.AttackCommand attack && attack.Target == ship) ?? 0
            : 0,
        _ => DeliverRun.ShipMeasure(c, Ship(c), name),
    };
}
