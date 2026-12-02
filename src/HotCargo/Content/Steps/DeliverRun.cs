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

namespace HotCargo.Content;

/// <summary>
/// Spec 2632, 2639: the runtime of <see cref="DeliverStep"/>. The arrival rule (requirement 1877) and the loss rules are the same for
/// every role; the role moves the ship: the escort keeps the pace of the players and holds alone, the lead follows the nearest player
/// ship, a towed ship has no AI. The escort and the lead run the guard rule (requirements 1881 to 1885, <see cref="EscortGuard"/>).
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoDeliver")]
internal sealed class DeliverRun : StepRun<DeliverStep>
{
    /// <summary>Where the route starts: the ship's place when the step starts (requirement 1855).</summary>
    [Serialize(Optional = true)] public Vector2 Origin;
    /// <summary>Spec 1855: a stop on the way when the straight route passes a sun too close; null once passed.</summary>
    [Serialize(Optional = true)] public Vector2? Via;
    [Serialize(Optional = true)] public bool Ambushed;
    [Serialize(Optional = true)] public EscortGuardState Guard = new();

    /// <summary>Spec 1893: ambushes and guard raids carry the convoy raider tag, so they want the ship (ConvoyTargetPatch).</summary>
    static readonly ID<SimObjectSpawner> RaiderTag = new("hc_escort_raider");
    static readonly ID<SimObjectSpawner> SunTag = new("sun");

    ObjectiveTargetShip Ship(StepContext c) => MeetRun.ShipOf(c, Def(c).Ship);

    internal override ObjectiveTargetShip? StepShip(StepContext c) => Ship(c);

    /// <summary>The destination as a circle: a ship's hull, else the point of a marker (no hull).</summary>
    static Circle? Destination(StepContext c, DeliverStep d)
    {
        var to = c.Mission.SpawnOf(d.To);
        // A station is a live ship of the sim only while the players are near; in stasis its hull is unknown, so the step waits.
        // A live station can carry another object ID than its spawner, so a station is also found by its place (ShipDelivery.StationAt).
        if (to.Ships.FirstOrDefault() is { } ship) return (c.Sim.Ships[ship.ShipID] ?? ShipDelivery.StationAt(c.Sim, to.Location))?.DetWorldBoundingCircle;
        return new Circle(to.Location, 0f);
    }

    static Vector2 DestinationPoint(StepContext c, DeliverStep d) => c.Mission.SpawnOf(d.To) is var to && to.Ships.FirstOrDefault()?.DetLocation() is { } at ? at : to.Location;

    internal override void Start(StepContext c)
    {
        var d = Def(c);
        var at = Ship(c).DetLocation() ?? c.Mission.SpawnOf(d.Ship).Location;
        Origin = at;
        var t = c.T;
        if (d.Role is EscortRole escort)
        {
            Guard.LostSeconds = EscortGuard.CheckLostSeconds(c.Sim, escort.LostSeconds(t));
            // Spec 1855: when the straight route from here passes a sun closer than the route sun clearance, the ship first flies back to
            // where it spawned, where the checked route began.
            var origin = c.Mission.SpawnOf(d.Ship).Location;
            var suns = c.Sim.Doodads.Where(x => x.Tags?.Contains(SunTag) == true).Select(x => N(x.Location));
            if (!MissionModel.RouteClear(N(at), N(DestinationPoint(c, d)), ContentSpawnText.RouteSunClearance, suns))
            {
                Via = origin;
                Origin = origin;
            }
        }
        else if (d.Role is LeadRole lead) Guard.LostSeconds = EscortGuard.CheckLostSeconds(c.Sim, lead.LostSeconds(t));
        Log.Info($"content deliver {c.Step.Name}: from {Origin} to {DestinationPoint(c, d)}{(Via is { } v ? $" via {v}" : "")}");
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
            c.Mission.Fail(c.Game, why, null);
            return null;
        }
        if (d.Role is EscortRole or LeadRole)
        {
            // Spec 1881 to 1883: the guard rule runs, also in stasis, where only its clock can lose the ship.
            bool guarded = EscortGuard.Tick(c.Sim, target, Guard, c.Mission.Tier, RaiderTag, c.Track.Changed, () => c.Mission.Fail(c.Game, "taken", null));
            if (c.Mission.Completion != CompletionState.InProgress || target.TargetShip is not { } ship) return null;
            // Spec 2698: every escort role arrives only while guarded, so it never completes alone.
            if (guarded && Arrived(c, d, ship) is { } done) return done;
            if (d.Role is EscortRole escort) Escort(c, d, escort, ship, guarded);
            else Lead(c, d, ship, guarded);
            return null;
        }
        return c.Sim.Ships[target.ShipID] is { } hulk ? Arrived(c, d, hulk) : null;
    }

    static bool Exists(SimRoot sim, ObjectID id) => sim.Ships[id] is not null || sim.Stasis[id] is not null;

    /// <summary>Spec 1877: the shared arrival rule. Arrival comes first: no ambush on the last tick.</summary>
    Vector2? Arrived(StepContext c, DeliverStep d, Ship ship)
    {
        if (Destination(c, d) is not { } dest || !ShipDelivery.Arrived(c.Game, ship.DetWorldBoundingCircle, dest)) return null;
        Log.Info($"content deliver {c.Step.Name}: {ship.Metadata.PlainShipName} arrived");
        c.Mission.RemoveMarkers(c.Sim, c.Mission.SpawnOf(d.To));
        return ship.DetWorldCenter;
    }

    /// <summary>Spec 1887, 1889: guarded, the escort keeps the pace of the nearest player ship; alone, it holds. The ambush at a share of the route.</summary>
    void Escort(StepContext c, DeliverStep d, EscortRole role, Ship ship, bool guarded)
    {
        var dest = DestinationPoint(c, d);
        if (Via is { } via && ShipDelivery.Arrived(c.Game, ship.DetWorldBoundingCircle, new Circle(via, 0f))) Via = null;
        if (guarded) EscortGuard.PaceTo(c.Sim, ship, Via ?? dest);
        else MoveOrder.To(ship, Guard.HoldAt ?? ship.DetWorldCenter, 0f);
        var t = MissionArea.TunablesFor(c.Game);
        // Spec 1889: only while guarded, so a player ship is within EscortGuardRadius and every raider spawns live.
        if (Ambushed || role.Ambush is not { } ambush || !guarded
            || MissionModel.RouteProgress(Origin.DistanceTo(dest), ship.DetWorldCenter.DistanceTo(dest)) < t.EscortAmbushAt) return;
        Ambushed = true;
        float lead = Math.Min(t.EscortAmbushLead, ship.DetWorldCenter.DistanceTo(dest));
        var root = ship.DetWorldCenter + (dest - ship.DetWorldCenter).Normalize() * lead;
        Log.Info($"content deliver {c.Step.Name}: ambush at {root}");
        c.Mission.RunEffects(c.Sim, [Outcomes.Spawn(ambush)], root);
    }

    /// <summary>Spec 1892, 1893: guarded, the courier follows the nearest player ship; alone, it holds. One raid at Missions.LeadAmbushAt.</summary>
    void Lead(StepContext c, DeliverStep d, Ship ship, bool guarded)
    {
        var t = MissionArea.TunablesFor(c.Game);
        if (!guarded)
        {
            if (Guard.HoldAt is { } hold) MoveOrder.To(ship, hold, t.LeadFollowSlack);
            return;
        }
        Vector2 at = ship.DetWorldCenter;
        var leader = c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(h => h.DetWorldCenter.DistanceSquaredTo(at)).ThenBy(h => h.UniqueID).FirstOrDefault();
        if (leader is not null)
        {
            var spot = MissionModel.FollowSpot(N(leader.DetWorldCenter), leader.DetWorldBoundingCircle.Radius, N(at), ship.DetWorldBoundingCircle.Radius, t.LeadFollowGap);
            MoveOrder.To(ship, new Vector2(spot.X, spot.Y), t.LeadFollowSlack);
        }
        var dest = DestinationPoint(c, d);
        float progress = MissionModel.RouteProgress(Math.Max(1f, Origin.DistanceTo(dest)), at.DistanceTo(dest));
        if (Ambushed || progress < t.LeadAmbushAt) return;
        Ambushed = true;
        Errors.Guard("lead ambush", () =>
        {
            int count = EscortGuard.SpawnRaid(c.Sim, at, at.DirectionTo(dest), t.LeadAmbushDistanceMin, t.LeadAmbushDistanceMax, Guard, c.Mission.Tier, RaiderTag);
            Log.Info($"content deliver {c.Step.Name}: lead ambush, {count} ships at progress {progress:0.00}");
            Ux.UxKit.ChatLine(c.Game, Cosmoteer.Localization.Strings.FormatText("HotCargoObjectives/LeadAmbushFmt", ship.Metadata.XmlShipName));
        });
    }

    internal override void Lines(StepContext c, List<Objective.DisplayLine> lines)
    {
        base.Lines(c, lines);
        if (Def(c).Role is EscortRole or LeadRole && EscortGuard.AloneLine(Guard, Ship(c).GetXmlTargetName(c.Game.Sim), c.Game) is { } alone) lines.Add(alone);
    }

    internal override IEnumerable<ObjectID> Markers => Guard.MarkerId is { } id ? [id] : [];

    internal override int Shown(StepContext c) => Def(c).Role is TowedRole ? 0 : EscortGuard.ShownSeconds(Guard, c.Game);

    /// <summary>Spec 1854, 1895: the map ring of the destination that the hull must reach; a tow marks the hulk.</summary>
    internal override Circle? Area(StepContext c)
    {
        var d = Def(c);
        // A towed hulk is marked live or in stasis (a junk hull is no vanilla target ship, so by ID).
        if (d.Role is TowedRole)
            return (c.Sim.Ships[Ship(c).ShipID]?.DetWorldCenter ?? (c.Sim.Stasis[Ship(c).ShipID] as Cosmoteer.Simulation.Stasis.StasisSpawner)?.Location) is { } hulk ? new Circle(hulk, 600f) : null;
        return Destination(c, d) is { } dest ? ShipDelivery.Area(c.Game, dest) : null;
    }

    internal override (Vector2 From, Vector2 To)? Route(StepContext c) => (Origin, DestinationPoint(c, Def(c)));

    /// <summary>Where the ship goes now: its stop, else its destination.</summary>
    internal Vector2 Way(StepContext c) => Via ?? DestinationPoint(c, Def(c));

    internal override Vector2? Where(StepContext c) => Ship(c).DetLocation() ?? c.Mission.SpawnOf(Def(c).Ship).Location;

    internal override FocusTarget? Focus(StepContext c) => FocusOn(c, Ship(c));

    /// <summary>Spec 2292: the ship when it is on radar, else its place (also in stasis).</summary>
    internal static FocusTarget FocusOn(StepContext c, ObjectiveTargetShip ship) => new(c.Mission.NodeId, ship.TargetShip, null, ship.DetLocation());

    internal override bool Guards(StepContext c) => true;

    internal override double? Measure(StepContext c, string name)
    {
        var d = Def(c);
        var at = Ship(c).DetLocation();
        var dest = DestinationPoint(c, d);
        return name switch
        {
            "alone" => Guard.Guarded ? 0 : 1,
            "exposed" => Guard.ExposedSeconds,
            "raided" => Guard.Raided ? 1 : 0,
            "ring" => Guard.MarkerId is { } id && c.Sim.Doodads[id] is not null ? 1 : 0,
            "lost_after" => Guard.LostAfter(MissionArea.TunablesFor(c.Game)),
            "left" => EscortGuard.ShownSeconds(Guard, c.Game),
            "live" => Ship(c).TargetShip is null ? 0 : 1,
            "ambushed" => Ambushed ? 1 : 0,
            "via" => Via is null ? 0 : 1,
            "dist" => at is { } a ? a.DistanceTo(dest) : -1,
            "route" => Origin.DistanceTo(dest),
            "progress" => at is { } p ? MissionModel.RouteProgress(Math.Max(1f, Origin.DistanceTo(dest)), p.DistanceTo(dest)) : -1,
            "waiting" => 0,
            // The hull gap from the ship to its destination, -1 while either is not live.
            "dest_gap" => Destination(c, d) is { } dc && c.Sim.Ships[Ship(c).ShipID] is { } live
                ? Missions.Mechanics.MechanicsModel.Gap(live.DetWorldCenter.DistanceTo(dc.Center), live.DetWorldBoundingCircle.Radius, dc.Radius) : -1,
            "danger" => Danger(c, d),
            "area_on_dest" => Area(c) is { } area && area.Center == dest ? 1 : 0,
            _ => ShipMeasure(c, Ship(c), name),
        };
    }

    /// <summary>Spec 1890: the main danger of a watched route (RouteDanger as a number), -1 for another destination.</summary>
    internal static double Danger(StepContext c, DeliverStep d) =>
        c.Mission.SpawnOf(d.To).Note is { Length: > 0 } note ? (int)Enum.Parse<RouteDanger>(note) : -1;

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
            _ => null,
        };
    }

    /// <summary>Tests (ms_lead): every player ship this far (hull to hull) ahead of the ship toward the destination, fanned out 20 degrees apart.</summary>
    internal void LeadPlayers(StepContext c, float gap)
    {
        var ship = c.Sim.Ships[Ship(c).ShipID] ?? throw new InvalidOperationException($"{c.Step.Name}: the ship is not live");
        float toward = ship.DetWorldCenter.DirectionTo(DestinationPoint(c, Def(c)));
        int i = 0;
        foreach (var s in c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).ToList())
        {
            float angle = toward + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * MathF.PI / 9f;
            i++;
            // An old move order would fly the ship on (co-op: the client's ship had one).
            s.Commands.Clear();
            Dev.Autotest.Teleport(s, ship.DetWorldCenter + Vector2.FromAngle(angle) * (ship.WorldBoundingRadius + gap + s.WorldBoundingRadius));
        }
    }

    /// <summary>Tests (ms_advance): the live ship at this share of its route, the players next to it on the destination side.</summary>
    internal void Advance(StepContext c, float share)
    {
        var ship = c.Sim.Ships[Ship(c).ShipID] ?? throw new InvalidOperationException($"{c.Step.Name}: the ship is not live; bring a player near it first");
        var dest = DestinationPoint(c, Def(c));
        var at = Origin + (dest - Origin) * share;
        Dev.Autotest.Teleport(ship, at);
        foreach (var s in c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).ToList())
            Dev.Autotest.Teleport(s, Dev.Autotest.ClearSpotNear(c.Sim, at + (dest - at).Normalize() * 300f, 100f, s.WorldBoundingRadius));
    }

    /// <summary>Tests (ms_set exposed n): the escort was alone for n seconds.</summary>
    internal void Expose(double seconds) => Guard.ExposedSeconds = seconds;

    /// <summary>
    /// Tests (ms_step): the ship goes next to the destination, then the players. A station in stasis has no known hull, so the spot uses its
    /// center only: 700 past the ship's own radius is inside DeliveryRadius for any station radius, as the old tow test did.
    /// </summary>
    internal override void Finish(StepContext c)
    {
        var d = Def(c);
        var ship = c.Sim.Ships[Ship(c).ShipID] ?? throw new InvalidOperationException($"{c.Step.Name}: the ship is not live; bring a player near it first");
        var at = DestinationPoint(c, d) + new Vector2(ship.DetWorldBoundingCircle.Radius + Math.Min(700f, ShipDelivery.Gap(c.Game) - 100f), 0f);
        Dev.Autotest.Teleport(ship, at);
        // The nearest player stays within half of EscortPaceGap of the ship's hull: an escort or a lead arrives only while guarded (spec
        // 2698). TeleportPlayers puts the first player 400 beside the point that it gets.
        float gap = MissionArea.TunablesFor(c.Game).EscortPaceGap / 2f;
        Missions.MissionArea.TeleportPlayers(at + new Vector2(ship.DetWorldBoundingCircle.Radius + gap - 400f, 0f), clear: true);
    }

    static System.Numerics.Vector2 N(Vector2 v) => new(v.X, v.Y);
}
