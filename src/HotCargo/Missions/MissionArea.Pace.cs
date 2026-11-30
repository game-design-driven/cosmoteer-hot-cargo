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

    /// <summary>Puts the player ships in a line behind the live convoy escort on its way, the first hull <paramref name="gap"/> from its hull. Returns the way's direction.</summary>
    static Vector2 LineUpBehind(float gap)
    {
        var o = RequireEscort();
        Ship escort = o.Escort.TargetShip ?? throw new InvalidOperationException("escort is not live; run hc_escort_goto first");
        var sim = RequireSim();
        Vector2 dir = ((o.Via ?? o.Destination) - escort.DetWorldCenter).Normalize();
        float behind = escort.WorldBoundingRadius + gap;
        foreach (Ship s in sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).ToList())
        {
            behind += s.WorldBoundingRadius;
            Autotest.Teleport(s, Autotest.ClearSpotNear(sim, escort.DetWorldCenter - dir * behind, 0f, s.WorldBoundingRadius));
            behind += s.WorldBoundingRadius + 100f;
        }
        return dir;
    }

    static void RegisterPaceAutotest()
    {
        // hc_guard_walk <speed>: a guard of a fixed speed. The player ships go in a line behind the convoy escort on its way, and every sim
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
                if (RequireEscort() is { Completion: Cosmoteer.Modes.Career.Missions.CompletionState.InProgress } e && e.Escort.TargetShip is { } ship)
                {
                    Circle c = ship.DetWorldBoundingCircle;
                    _walkMaxGap = Math.Max(_walkMaxGap, tickSim.Ships.HumanPlayerSignificantShips.Min(h => c.Center.DistanceTo(h.DetWorldCenter) - c.Radius - h.DetWorldBoundingCircle.Radius));
                    if (!e.Guard.Guarded) _walkAloneSeconds += (float)tickSim.FixedUpdater.Interval.Seconds;
                }
            });
            game.EventHub.Tick += _walk;
            Autotest.Wait(1);
        };
        // hc_guard_gap <gap>: the player ships in a line behind the convoy escort on its way, the first one's hull this far from its hull.
        Autotest.Commands["hc_guard_gap"] = arg =>
        {
            float gap = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
            LineUpBehind(gap);
            Autotest.Wait(2);
        };
        Autotest.Fields["hc_walk_max_gap"] = () => _walkMaxGap;
        Autotest.Fields["hc_walk_alone"] = () => _walkAloneSeconds;
        // Spec 1889: convoy raiders that the game holds frozen far from the players (stasis). They never shoot.
        Autotest.Fields["hc_escort_raiders_frozen"] = () => TaggedShips(RequireSim(), "hc_escort_raider").Count(t => t.Live is null);
    }
}
