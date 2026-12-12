using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Halfling;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;
using HotCargo.Missions;
using HotCargo.Content.Escorts;

namespace HotCargo.Content;

/// <summary>
/// Spec 2632, 2639: the runtime of <see cref="DeliverStep"/>. The arrival rule (requirement 1877) and the loss rules are the same for
/// every role; the role (<see cref="RoleRun"/>) says when the ship can arrive and moves it.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoDeliver")]
internal sealed class DeliverRun : StepRun<DeliverStep>
{
    /// <summary>Where the route starts: the ship's place when the step starts (requirement 1855), or the stop on the way.</summary>
    [Serialize(Optional = true)] public Vector2 Origin;
    /// <summary>The runtime of the step's role with its state; set when the step starts.</summary>
    [Serialize(Optional = true)] public RoleRun? Role;

    RoleRun RoleOf(StepContext c) => Role ?? throw new InvalidOperationException($"{c.Step.Name}: the Deliver has no role runtime; it did not start");

    internal ObjectiveTargetShip Ship(StepContext c) => MeetRun.ShipOf(c, Def(c).Ship);

    internal override ObjectiveTargetShip? StepShip(StepContext c) => Ship(c);

    /// <summary>The destination as a circle: a ship's hull, else the point of a marker (no hull).</summary>
    Circle? Destination(StepContext c)
    {
        var to = c.Mission.SpawnOf(Def(c).To);
        // Within: the ship's center must come within the distance of the destination's place (also in stasis).
        if (Def(c).Within is { } within) return new Circle(DestinationPoint(c), within(c.T));
        // A station is a live ship of the sim only while the players are near; in stasis its hull is unknown, so the step waits.
        // A live station can carry another object ID than its spawner, so a station is also found by its place (ShipDelivery.StationAt).
        if (to.Ships.FirstOrDefault() is { } ship) return (c.Sim.Ships[ship.ShipID] ?? ShipDelivery.StationAt(c.Sim, to.Location))?.DetWorldBoundingCircle;
        // Spec 1864: a field (a spawn with a radius) counts as reached at half its radius, where its rocks start.
        return new Circle(to.Location, to.Radius / 2f);
    }

    internal Vector2 DestinationPoint(StepContext c) => c.Mission.SpawnOf(Def(c).To) is var to && to.Ships.FirstOrDefault()?.DetLocation() is { } at ? at : to.Location;

    internal override void Start(StepContext c)
    {
        var d = Def(c);
        Origin = Ship(c).DetLocation() ?? c.Mission.SpawnOf(d.Ship).Location;
        Role = d.Role.NewRun();
        Role.Start(c, this);
        Log.Info($"content deliver {c.Step.Name}: from {Origin} to {DestinationPoint(c)}{(Role.Via is { } v ? $" via {v}" : "")}");
        foreach (var id in c.Mission.SpawnOf(d.To).Markers)
            if (c.Sim.Doodads[id] is Cosmoteer.Simulation.Doodads.POIDoodad poi) poi.IsUndiscovered = false;
    }

    internal override Vector2? Tick(StepContext c)
    {
        var d = Def(c);
        var target = Ship(c);
        if (d.Gone(c.Mission, c.Game) is { } why)
        {
            Log.Info($"content deliver {c.Step.Name}: {why}");
            c.Mission.Fail(c.Game, why, null, targetLost: true);
            return null;
        }
        // Spec 2636: the role first, then the arrival (requirement 1877), then the role moves the ship.
        var role = RoleOf(c);
        bool mayArrive = role.Tick(c, this, target);
        // A junk hull (a towed derelict) is no vanilla target ship, so the sim's ship by ID.
        if (c.Mission.Completion != CompletionState.InProgress || c.Sim.Ships[target.ShipID] is not { } ship) return null;
        // Spec 2637: with a Confirm order, the step completes on the click, which only an arrived ship enables.
        bool confirm = d.Orders.Any(o => o.Order is ConfirmOrder);
        if (confirm ? Confirmed : mayArrive && IsArrived(c, ship))
        {
            Log.Info($"content deliver {c.Step.Name}: {ship.Metadata.PlainShipName} arrived{(confirm ? ", and a player confirmed" : "")}");
            c.Mission.RemoveMarkers(c.Sim, c.Mission.SpawnOf(d.To));
            return ship.DetWorldCenter;
        }
        role.Move(c, this, ship);
        return null;
    }

    /// <summary>Spec 1877: the shared arrival rule; with Within, the ship's center within the distance of the destination's place.</summary>
    bool IsArrived(StepContext c, Ship ship) => Destination(c) is { } dest
        && (Def(c).Within is null ? ShipDelivery.Arrived(c.Game, ship.DetWorldBoundingCircle, dest) : ship.DetWorldCenter.DistanceTo(dest.Center) <= dest.Radius);

    /// <summary>Spec 2637: a Confirm order is enabled while the live ship has arrived.</summary>
    internal override bool Ready(StepContext c) => c.Sim.Ships[Ship(c).ShipID] is { } ship && IsArrived(c, ship);

    /// <summary>The share of the route that the live ship made, or null while it is not live.</summary>
    float? Progress(StepContext c) => c.Sim.Ships[Ship(c).ShipID] is { } ship
        ? MissionModel.RouteProgress(Math.Max(1f, Origin.DistanceTo(DestinationPoint(c))), ship.DetWorldCenter.DistanceTo(DestinationPoint(c))) : null;

    /// <summary>Requirement 1889: a guarded role counts the share only while guarded, so a player ship is near and every raider spawns live.</summary>
    internal override float? Share(StepContext c) => RoleOf(c).Counts ? Progress(c) : null;

    /// <summary>At the ship, heading to the destination; the reach is the distance left.</summary>
    internal override EffectPlace TriggerPlace(StepContext c)
    {
        var at = c.Sim.Ships[Ship(c).ShipID]?.DetWorldCenter ?? Where(c) ?? Origin;
        var dest = DestinationPoint(c);
        return new(at, at.DirectionTo(dest), at.DistanceTo(dest));
    }

    internal override ObjectiveTargetShip? EscortShip(StepContext c) => RoleOf(c).Escorts ? Ship(c) : null;

    internal override EscortGuardState? Guard => Role?.Guard;

    internal override IEnumerable<ObjectID> Markers => Role?.Markers ?? [];

    internal override void Lines(StepContext c, List<Objective.DisplayLine> lines)
    {
        base.Lines(c, lines);
        RoleOf(c).Lines(c, this, lines);
    }

    /// <summary>Spec 1854, 1895: the map ring of the destination that the hull must reach; a tow marks the hulk.</summary>
    internal override Circle? Area(StepContext c) =>
        RoleOf(c).Area(c, this) ?? (Destination(c) is not { } dest ? null : Def(c).Within is null ? ShipDelivery.Area(c.Game, dest) : dest);

    internal override (Vector2 From, Vector2 To)? Route(StepContext c) => (Origin, DestinationPoint(c));

    /// <summary>Where the ship goes now: its stop, else its destination.</summary>
    internal override Vector2? Way(StepContext c) => RoleOf(c).Via ?? DestinationPoint(c);

    internal override Vector2? Where(StepContext c) => Ship(c).DetLocation() ?? c.Mission.SpawnOf(Def(c).Ship).Location;

    internal override FocusTarget? Focus(StepContext c) => FocusOn(c, Ship(c));

    /// <summary>Spec 2292: the ship when it is on radar, else its place (also in stasis).</summary>
    internal static FocusTarget FocusOn(StepContext c, ObjectiveTargetShip ship) => new(c.Mission.NodeId, ship.TargetShip, null, ship.DetLocation());

    internal override bool Guards(StepContext c) => true;

    internal override string? Fill(StepContext c, Token token) => token.Key switch
    {
        TokenKey.WithinKm => ((Def(c).Within ?? throw new InvalidOperationException($"{c.Step.Name}: within_km needs a Deliver with Within"))(c.T) / 1000f)
            .ToString("0.#", System.Globalization.CultureInfo.InvariantCulture),
        _ => null,
    };

    internal override double? Measure(StepContext c, string name)
    {
        var at = Ship(c).DetLocation();
        var dest = DestinationPoint(c);
        return RoleOf(c).Measure(c, name) ?? name switch
        {
            "live" => Ship(c).TargetShip is null ? 0 : 1,
            "dist" => at is { } a ? a.DistanceTo(dest) : -1,
            "route" => Origin.DistanceTo(dest),
            "progress" => Progress(c) ?? -1,
            "waiting" => 0,
            // The hull gap from the ship to its destination, -1 while either is not live.
            "dest_gap" => Destination(c) is { } dc && c.Sim.Ships[Ship(c).ShipID] is { } live
                ? Missions.Mechanics.MechanicsModel.Gap(live.DetWorldCenter.DistanceTo(dc.Center), live.DetWorldBoundingCircle.Radius, dc.Radius) : -1,
            "danger" => c.Mission.SpawnOf(Def(c).To).Danger is { } danger ? (int)danger : -1,
            "area_on_dest" => Area(c) is { } area && area.Center == dest ? 1 : 0,
            _ => ShipMeasure(c, Ship(c), name),
        };
    }

    /// <summary>Tests: measures of a step's ship (live only): parts, weapons, speed, and the hull gap to the nearest player ship.</summary>
    internal static double? ShipMeasure(StepContext c, ObjectiveTargetShip target, string name)
    {
        // A junk hull (a towed derelict) is no vanilla target ship, so the sim's ship by ID.
        var ship = c.Sim.Ships[target.ShipID];
        double Live(Func<Ship, double> f) => ship is null ? throw new InvalidOperationException($"{c.Step.Name}: the ship is not live; bring a player near it first") : f(ship);
        return name switch
        {
            "parts" => Live(s => s.Parts.Count),
            "weapons" => Live(s => s.Weapons.GetTotalFirePower()),
            "speed" => Live(s => s.Physics.Body?.LinearVelocity.Length() ?? 0f),
            "junk" => Live(s => s.IsJunk ? 1 : 0),
            // Spec 1852: the comms button of the local player flashes for a hail of the ship.
            "hailing" => c.Sim.Mode is Cosmoteer.Modes.Career.CareerSimModeManager m && ship is not null && m.IsShipHailingLocalPlayer(ship) ? 1 : 0,
            // Spec 1337: a ship that a mission uses has no strategy modules (no scavenging): 0.
            "strategies" => Live(s => s.AI?.StrategyModules.Count ?? 0),
            // 1 while the ship's move order leads it toward where it goes (spec 1887: a pace point on the way, or the destination).
            "steering" => Live(s => c.Mission.Running.Select(t => t.Way).OfType<Vector2>().FirstOrDefault() is var way && way != default
                && s.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.MoveCommand { Location: { } to } && to.DistanceTo(way) < s.DetWorldCenter.DistanceTo(way)
                && (to - s.DetWorldCenter).Normalize().Dot(way - s.DetWorldCenter) >= 0.99f * s.DetWorldCenter.DistanceTo(way) ? 1 : 0),
            // The health of its parts as a percent: below 100 once it took a hit.
            "health" => Live(s => 100.0 * s.Parts.Sum(p => (double)p.Health) / Math.Max(1.0, s.Parts.Sum(p => (double)p.Rules.MaxHealth))),
            "gap" => Live(s => c.Sim.Ships.HumanPlayerSignificantShips.Min(h => h.DetWorldCenter.DistanceTo(s.DetWorldCenter) - h.DetWorldBoundingCircle.Radius - s.DetWorldBoundingCircle.Radius)),
            // Spec 2433: the hull share in percent (the Hull token), so a lost part counts, unlike "health".
            "hull" => Live(s => 100.0 * Hunters.HunterOrders.HealthFraction(s)),
            "crew" => Live(s => s.Crew.Assigned.Count),
            // The cells that burn, and the cells with fire foam: vanilla crew put foam on a burning cell (statuses/fire/fire.rules).
            "fire" => Live(s => s.Statuses.GetStatusCount(Status("cosmoteer.fire"))),
            "foam" => Live(s => s.Statuses.GetStatusCount(Status("cosmoteer.fire_foam"))),
            // Ships of the mission's raider allegiance whose attack order targets the ship.
            "raider_attacks" => Live(s => c.Mission.RaidAllegiance == 0 ? 0 : Enumerable.Range(0, c.Sim.Ships.Count).Select(i => c.Sim.Ships[i])
                .Count(r => r.Metadata.PlayerIndex == c.Mission.RaidAllegiance && r.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.AttackCommand a && a.Target == s)),
            _ => null,
        };
    }

    static Cosmoteer.Ships.Statuses.StatusType Status(string id) => GameApp.Rules.Statuses[new ID<Cosmoteer.Ships.Statuses.StatusType>(id)];

    /// <summary>Tests (ms_lead): every player ship this far (hull to hull) ahead of the ship toward the destination, fanned out 20 degrees apart.</summary>
    internal void LeadPlayers(StepContext c, float gap)
    {
        var ship = c.Sim.Ships[Ship(c).ShipID] ?? throw new InvalidOperationException($"{c.Step.Name}: the ship is not live");
        float toward = ship.DetWorldCenter.DirectionTo(DestinationPoint(c));
        int i = 0;
        foreach (var s in c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).ToList())
        {
            float angle = toward + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * MathF.PI / 9f;
            i++;
            // An old move order would fly the ship on (co-op: the client's ship had one).
            s.Commands.Clear();
            SimQueries.Teleport(s, ship.DetWorldCenter + Vector2.FromAngle(angle) * (ship.WorldBoundingRadius + gap + s.WorldBoundingRadius));
        }
    }

    /// <summary>Tests (ms_within): the live ship this far inside the Within distance of the destination, on its side, the players next to it.</summary>
    internal void PlaceWithin(StepContext c, float inside)
    {
        var ship = c.Sim.Ships[Ship(c).ShipID] ?? throw new InvalidOperationException($"{c.Step.Name}: the ship is not live; bring a player near it first");
        float within = (Def(c).Within ?? throw new InvalidOperationException($"{c.Step.Name}: the Deliver has no Within"))(c.T);
        var dest = DestinationPoint(c);
        var at = dest + (ship.DetWorldCenter - dest).Normalize() * (within - inside);
        SimQueries.Teleport(ship, at);
        SimQueries.TeleportPlayers(c.Sim, at, clear: true);
        TestHarness.Wait(3);
    }

    /// <summary>Tests (ms_advance): the live ship at this share of its route, the players next to it on the destination side.</summary>
    internal void Advance(StepContext c, float share)
    {
        var ship = c.Sim.Ships[Ship(c).ShipID] ?? throw new InvalidOperationException($"{c.Step.Name}: the ship is not live; bring a player near it first");
        var dest = DestinationPoint(c);
        var at = Origin + (dest - Origin) * share;
        SimQueries.Teleport(ship, at);
        foreach (var s in c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).ToList())
            SimQueries.Teleport(s, SimQueries.ClearSpotNear(c.Sim, at + (dest - at).Normalize() * 300f, 100f, s.WorldBoundingRadius));
    }

    /// <summary>
    /// Tests (ms_step): the ship goes next to the destination, then the players. A station in stasis has no known hull, so the spot uses its
    /// center only: 700 past the ship's own radius is inside DeliveryRadius for any station radius, as the old tow test did.
    /// </summary>
    internal override void Finish(StepContext c)
    {
        var ship = c.Sim.Ships[Ship(c).ShipID] ?? throw new InvalidOperationException($"{c.Step.Name}: the ship is not live; bring a player near it first");
        var at = DestinationPoint(c) + new Vector2(ship.DetWorldBoundingCircle.Radius + Math.Min(700f, ShipDelivery.Gap(c.Game) - 100f), 0f);
        SimQueries.Teleport(ship, at);
        // The nearest player stays within half of EscortPaceGap of the ship's hull: an escort or a lead arrives only while guarded (spec
        // 2698). TeleportPlayers puts the first player 400 beside the point that it gets.
        float gap = c.T.Missions.EscortPaceGap / 2f;
        SimQueries.TeleportPlayers(c.Sim, at + new Vector2(ship.DetWorldBoundingCircle.Radius + gap - 400f, 0f), clear: true);
        TestHarness.Wait(3);
    }

}
