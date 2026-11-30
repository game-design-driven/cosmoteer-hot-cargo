using Cosmoteer.Game;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Missions;

/// <summary>Test commands of the escort pace (spec 1887 to 1889).</summary>
public static partial class MissionArea
{
    static EventHandler<SimRoot>? _walk;
    static float _walkMaxGap, _walkAloneSeconds;

    /// <summary>
    /// The player ships in the order that a test lines them up near an escort: ships without an AI of their own first, so an autonomous
    /// ship (co-op: a scavenger) that flies off by itself is never the one nearest to the escort. Then by ship ID.
    /// </summary>
    static List<Ship> GuardLine(SimRoot sim) =>
        [.. sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.AI is null && !HotCargo.Autonomy.Autonomous.IsAutonomous(s) ? 0 : 1).ThenBy(s => s.UniqueID)];

    /// <summary>Where the newest escort goes now: the convoy's stop or destination, the courier's jump point, the miner's field or station.</summary>
    static Vector2 WayOf(IMeetingEscort o) => o switch
    {
        EscortObjective e => e.Via ?? e.Destination,
        LeadObjective l => l.Destination,
        Mechanics.MiningEscortObjective m => m.Phase == Mechanics.MiningEscortPhase.Return
            ? m.Station.DetLocation() ?? throw new InvalidOperationException("station is not in this system")
            : m.Field,
        _ => throw new InvalidOperationException($"no way known for {o.GetType().Name}"),
    };

    /// <summary>Puts the player ships in a line behind the newest live escort on its way, the first hull <paramref name="gap"/> from its hull. Returns the way's direction.</summary>
    static Vector2 LineUpBehind(float gap)
    {
        var o = RequireGuarded();
        Ship escort = o.Escort.TargetShip ?? throw new InvalidOperationException("escort is not live; bring the players to it first");
        var sim = RequireSim();
        Vector2 dir = (WayOf(o) - escort.DetWorldCenter).Normalize();
        float behind = escort.WorldBoundingRadius + gap;
        foreach (Ship s in GuardLine(sim))
        {
            behind += s.WorldBoundingRadius;
            s.Commands.Clear();
            Autotest.Teleport(s, Autotest.ClearSpotNear(sim, escort.DetWorldCenter - dir * behind, 0f, s.WorldBoundingRadius));
            behind += s.WorldBoundingRadius + 100f;
        }
        return dir;
    }

    static void RegisterPaceAutotest()
    {
        // hc_guard_walk <speed>: a guard of a fixed speed. The player ships go in a line behind the newest escort on its way, and every sim
        // tick they move on along it at this speed. 0 stops them. Fields: hc_walk_max_gap, the largest hull gap from the escort to the
        // nearest player ship while they walk; hc_walk_alone, the game seconds that the escort was alone meanwhile.
        Autotest.Commands["hc_guard_walk"] = arg =>
        {
            float speed = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
            var game = RequireRun().Game;
            if (_walk is not null) game.EventHub.Tick -= _walk;
            _walk = null;
            if (speed == 0f) return;
            Vector2 dir = LineUpBehind(100f);
            _walkMaxGap = 0f;
            _walkAloneSeconds = 0f;
            _walk = Errors.Guarded<SimRoot>("hc_guard_walk", (_, tickSim) =>
            {
                float step = speed * (float)tickSim.FixedUpdater.Interval.Seconds;
                foreach (Ship s in tickSim.Ships.HumanPlayerSignificantShips.ToList()) Autotest.Teleport(s, s.DetWorldCenter + dir * step);
                if (RequireGuarded() is var e && ((Cosmoteer.Modes.Career.Missions.Objectives.Objective)e).Completion == Cosmoteer.Modes.Career.Missions.CompletionState.InProgress && e.Escort.TargetShip is { } ship)
                {
                    Circle c = ship.DetWorldBoundingCircle;
                    _walkMaxGap = Math.Max(_walkMaxGap, tickSim.Ships.HumanPlayerSignificantShips.Min(h => c.Center.DistanceTo(h.DetWorldCenter) - c.Radius - h.DetWorldBoundingCircle.Radius));
                    if (!e.Guard.Guarded) _walkAloneSeconds += (float)tickSim.FixedUpdater.Interval.Seconds;
                }
            });
            game.EventHub.Tick += _walk;
            Autotest.Wait(1);
        };
        // hc_guard_gap <gap>: every player ship this far (hull to hull) from the newest escort (any escort, the miner too), on the side of
        // the first one, fanned out 20 degrees apart. All at the same gap: a ship whose tactics fly it off leaves another.
        Autotest.Commands["hc_guard_gap"] = arg =>
        {
            float gap = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
            Ship escort = RequireGuarded().Escort.TargetShip ?? throw new InvalidOperationException("escort is not live");
            var players = GuardLine(RequireSim());
            float side = players.Count == 0 || players[0].DetWorldCenter == escort.DetWorldCenter ? 0f : escort.DetWorldCenter.DirectionTo(players[0].DetWorldCenter);
            for (int i = 0; i < players.Count; i++)
            {
                Ship s = players[i];
                float angle = side + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * MathF.PI / 9f;
                s.Commands.Clear();
                Autotest.Teleport(s, escort.DetWorldCenter + Vector2.FromAngle(angle) * (escort.WorldBoundingRadius + gap + s.WorldBoundingRadius));
            }
            Autotest.Wait(2);
        };
        // hc_lead_ships: one log line for the courier and one for each player ship (hull gap to the courier, speed, order, AI).
        Autotest.Commands["hc_lead_ships"] = _ =>
        {
            var o = RequireLead();
            Ship c = o.Escort.TargetShip ?? throw new InvalidOperationException("courier is not live");
            Log.Info($"AUTOTEST LEAD courier at {c.DetWorldCenter} speed {c.Physics.Body?.LinearVelocity.Length():0} cmd {(c.Commands.CurConfirmedCommand as Cosmoteer.Ships.Commands.MoveCommand)?.Location} guarded {o.Guard.Guarded}");
            foreach (Ship s in GuardLine(RequireSim()))
                Log.Info($"AUTOTEST LEAD ship {s.Metadata.PlainShipName} p{s.Metadata.PlayerIndex} gap {s.DetWorldCenter.DistanceTo(c.DetWorldCenter) - s.DetWorldBoundingCircle.Radius - c.DetWorldBoundingCircle.Radius:0} speed {s.Physics.Body?.LinearVelocity.Length():0} cmd {s.Commands.CurConfirmedCommand?.GetType().Name} ai {s.AI is not null}");
        };
        Autotest.Fields["hc_walk_max_gap"] = () => _walkMaxGap;
        Autotest.Fields["hc_walk_alone"] = () => _walkAloneSeconds;
        // Spec 1889: convoy raiders that the game holds frozen far from the players (stasis). They never shoot.
        Autotest.Fields["hc_escort_raiders_frozen"] = () => TaggedShips(RequireSim(), "hc_escort_raider").Count(t => t.Live is null);
    }
}
