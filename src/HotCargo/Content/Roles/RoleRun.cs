using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Ships;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;
using HotCargo.Missions;
using HotCargo.Content.Escorts;

namespace HotCargo.Content;

/// <summary>
/// Spec 2639: the runtime of the role of a running <see cref="DeliverStep"/>, with the state that the role needs. Its Deliver saves it.
/// The Deliver runs the arrival rule and the loss rules (the same for every role); the role says when the ship can arrive and moves it.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialBaseType(Explicit = true)]
internal abstract class RoleRun
{
    /// <summary>Once, when the Deliver starts, after it set its origin.</summary>
    internal virtual void Start(StepContext c, DeliverRun deliver) { }

    /// <summary>Spec 2636: first in each tick. Returns true when the ship can arrive in this tick.</summary>
    internal abstract bool Tick(StepContext c, DeliverRun deliver, ObjectiveTargetShip target);

    /// <summary>After the arrival check, while the ship is live and has not arrived: moves the ship.</summary>
    internal virtual void Move(StepContext c, DeliverRun deliver, Ship ship) { }

    /// <summary>Requirement 1889: the share of the route counts for AtShare rows only while this is true.</summary>
    internal virtual bool Counts => true;

    /// <summary>The ship is an escort: the guard rule runs for it, and raiders want it (spec 1850 to 1855, 1893).</summary>
    internal virtual bool Escorts => false;

    /// <summary>The guard state (requirements 1881 to 1885), or null for a role without the guard rule.</summary>
    internal virtual EscortGuardState? Guard => null;

    /// <summary>Spec 1855: a stop on the way, or null.</summary>
    internal virtual Vector2? Via => null;

    /// <summary>The map area of the step, or null for the destination's area.</summary>
    internal virtual Circle? Area(StepContext c, DeliverRun deliver) => null;

    /// <summary>Lines under the step line.</summary>
    internal virtual void Lines(StepContext c, DeliverRun deliver, List<Objective.DisplayLine> lines) { }

    /// <summary>Tests (ms_m_&lt;name&gt;): a measure of the role, or null.</summary>
    internal virtual double? Measure(StepContext c, string name) => null;

    /// <summary>Markers that the role owns.</summary>
    internal virtual IEnumerable<ObjectID> Markers => [];
}

/// <summary>
/// Spec 2639: a role with the guard rule (requirements 1881 to 1885, <see cref="EscortGuard"/>). Guarded, the ship moves; alone it holds,
/// raiders find it, and after its time alone raiders take it. Only a guarded ship arrives (spec 2698).
/// </summary>
internal abstract class GuardedRoleRun : RoleRun
{
    [Serialize(Optional = true)] public EscortGuardState GuardState = new();

    /// <summary>Spec 1893: guard raids carry the convoy raider tag, so they want the ship (ConvoyTargetPatch).</summary>
    internal static readonly ID<SimObjectSpawner> RaiderTag = new("hc_escort_raider");

    internal override void Start(StepContext c, DeliverRun deliver)
    {
        GuardState.LostSeconds = EscortGuard.CheckLostSeconds(c.Sim, ((GuardedRole)DeliverRun.Def(c).Role).LostSeconds(c.T));
        // The guard raids are the mission's raiders, like its waves (WaveSpawn).
        GuardState.RaidAllegiance = c.Mission.Raiders(c.Sim);
    }

    internal override bool Tick(StepContext c, DeliverRun deliver, ObjectiveTargetShip target) =>
        // Spec 1881 to 1883: the guard rule runs, also in stasis, where only its clock can lose the ship.
        EscortGuard.Tick(c.Sim, target, GuardState, c.Mission.Tier, RaiderTag, c.Track.Changed, () => c.Mission.Fail(c.Game, "taken", null, targetLost: true));

    internal override bool Counts => GuardState.Guarded;
    internal override bool Escorts => true;
    internal override EscortGuardState Guard => GuardState;

    internal override void Lines(StepContext c, DeliverRun deliver, List<Objective.DisplayLine> lines)
    {
        if (EscortGuard.AloneLine(GuardState, deliver.Ship(c).GetXmlTargetName(c.Game.Sim), c.Game) is { } alone) lines.Add(alone);
    }

    internal override double? Measure(StepContext c, string name) => name switch
    {
        "alone" => GuardState.Guarded ? 0 : 1,
        "exposed" => GuardState.ExposedSeconds,
        "raided" => GuardState.Raided ? 1 : 0,
        "ring" => GuardState.MarkerId is { } id && c.Sim.Doodads[id] is not null ? 1 : 0,
        "lost_after" => GuardState.LostAfter(c.T.Missions),
        "left" => EscortGuard.ShownSeconds(GuardState, c.Game),
        _ => null,
    };

    internal override IEnumerable<ObjectID> Markers => GuardState.MarkerId is { } id ? [id] : [];
}

/// <summary>
/// Spec 1887, 1855: guarded, the escort keeps the pace of the nearest player ship; alone, it holds. When the straight route from its start
/// passes a sun closer than the route sun clearance, it first flies back to where it spawned, where the checked route began.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoEscortRole")]
internal sealed class EscortRun : GuardedRoleRun
{
    [Serialize(Optional = true)] public Vector2? ViaPoint;
    /// <summary>Spec 1864: game seconds until the next look for loose ore (<see cref="EscortRole.Collects"/>).</summary>
    [Serialize(Optional = true)] public double CollectIn;
    /// <summary>Spec 1864: the last look found loose ore, so the escort stops for it.</summary>
    [Serialize(Optional = true)] public bool Collecting;

    /// <summary>Game seconds between two looks for loose ore, as the old Mining Escort work step.</summary>
    const double CollectSeconds = 0.5;

    internal override Vector2? Via => ViaPoint;

    internal override void Start(StepContext c, DeliverRun deliver)
    {
        base.Start(c, deliver);
        var spawned = c.Mission.SpawnOf(DeliverRun.Def(c).Ship).Location;
        var suns = c.Sim.Doodads.Where(x => x.Tags?.Contains(SunTag) == true).Select(x => N(x.Location));
        if (MissionModel.RouteClear(N(deliver.Origin), N(deliver.DestinationPoint(c)), ContentSpawnText.RouteSunClearance, suns)) return;
        ViaPoint = spawned;
        deliver.Origin = spawned;
    }

    internal override void Move(StepContext c, DeliverRun deliver, Ship ship)
    {
        if (ViaPoint is { } via && ShipDelivery.Arrived(c.Game, ship.DetWorldBoundingCircle, new Circle(via, 0f))) ViaPoint = null;
        if (GuardState.Guarded && Collect(c, ship)) return;
        if (GuardState.Guarded) EscortGuard.PaceTo(c.Sim, ship, ViaPoint ?? deliver.DestinationPoint(c));
        else MoveOrder.To(ship, GuardState.HoldAt ?? ship.DetWorldCenter, 0f);
    }

    /// <summary>Spec 1864: true while the escort stops for loose ore of the field's ore within the radius (its collect orders stand).</summary>
    bool Collect(StepContext c, Ship ship)
    {
        if (((EscortRole)DeliverRun.Def(c).Role).Collects is not { } collects) return false;
        CollectIn -= c.Dt;
        if (CollectIn > 0) return Collecting;
        CollectIn = CollectSeconds;
        var (_, ore) = ContentMining.FieldOf(c.Mission.SpawnOf(collects.Field));
        Collecting = Missions.Mechanics.MinerWork.CollectLoose(c.Sim, ship, ore, collects.Radius(c.T)) > 0;
        // A move order would fly the escort past the ore.
        if (Collecting && ship.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.MoveCommand) ship.Commands.Clear();
        return Collecting;
    }

    internal override double? Measure(StepContext c, string name) => name switch
    {
        "via" => ViaPoint is null ? 0 : 1,
        // Tests: the ore of the field's ore in the escort's hold.
        "ore" when ((EscortRole)DeliverRun.Def(c).Role).Collects is { } collects && Escorted(c).TargetShip is { } ship
            => Missions.Mechanics.MinerWork.OreHeld(ship, ContentMining.FieldOf(c.Mission.SpawnOf(collects.Field)).Ore),
        _ => base.Measure(c, name),
    };

    static ObjectiveTargetShip Escorted(StepContext c) => MeetRun.ShipOf(c, DeliverRun.Def(c).Ship);

    static readonly ID<SimObjectSpawner> SunTag = new("sun");

    static System.Numerics.Vector2 N(Vector2 v) => new(v.X, v.Y);
}

/// <summary>Spec 1892: guarded, the courier follows the nearest player ship to Missions.LeadFollowGap behind it; alone, it holds.</summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoLeadRole")]
internal sealed class LeadRun : GuardedRoleRun
{
    internal override void Move(StepContext c, DeliverRun deliver, Ship ship)
    {
        if (!GuardState.Guarded)
        {
            if (GuardState.HoldAt is { } hold) MoveOrder.To(ship, hold, c.T.Missions.LeadFollowSlack);
            return;
        }
        Follow(c, ship);
    }

    /// <summary>The ship flies to the follow spot behind the nearest player ship (the lead gap and slack of requirement 2639).</summary>
    internal static void Follow(StepContext c, Ship ship)
    {
        var t = c.T.Missions;
        Vector2 at = ship.DetWorldCenter;
        var leader = c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(h => h.DetWorldCenter.DistanceSquaredTo(at)).ThenBy(h => h.UniqueID).FirstOrDefault();
        if (leader is null) return;
        var spot = MissionModel.FollowSpot(new(leader.DetWorldCenter.X, leader.DetWorldCenter.Y), leader.DetWorldBoundingCircle.Radius,
            new(at.X, at.Y), ship.DetWorldBoundingCircle.Radius, t.LeadFollowGap);
        MoveOrder.To(ship, new Vector2(spot.X, spot.Y), t.LeadFollowSlack);
    }
}

/// <summary>Spec 2639: the ship follows the nearest player ship, with no guard rule; it can arrive at any time.</summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoFollowRole")]
internal sealed class FollowRun : RoleRun
{
    internal override bool Tick(StepContext c, DeliverRun deliver, ObjectiveTargetShip target) => true;

    internal override void Move(StepContext c, DeliverRun deliver, Ship ship) => LeadRun.Follow(c, ship);
}

/// <summary>Spec 2631: no AI; a hulk counts while its hull exists, live or in stasis. The map marks the towed ship.</summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoTowedRole")]
internal sealed class TowedRun : RoleRun
{
    internal override bool Tick(StepContext c, DeliverRun deliver, ObjectiveTargetShip target) => true;

    // A junk hull is no vanilla target ship, so by ID.
    internal override Circle? Area(StepContext c, DeliverRun deliver)
    {
        var id = deliver.Ship(c).ShipID;
        return (c.Sim.Ships[id]?.DetWorldCenter ?? (c.Sim.Stasis[id] as Cosmoteer.Simulation.Stasis.StasisSpawner)?.Location) is { } hulk ? new Circle(hulk, 600f) : null;
    }
}
