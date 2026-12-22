using Cosmoteer.Data;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Halfling.Random;
using HotCargo.Core;

namespace HotCargo.Events;

/// <summary>
/// Abandoned ships (spec 764, 765). Vanilla 0.30.5 spawns abandoned civilian ships (junk allegiance, label "abandoned").
/// They carry loot (Hulks, spec 1124). Each run also has one relic ship (<see cref="Slots.Relic.Ship"/>) with 1 tech unit:
/// the vault senses it with a special message, and the Relic event opens when a ship comes close.
/// </summary>
public static class Abandoned
{
    public const string Label = "abandoned";
    public static readonly ID<SimObjectSpawner> RelicTag = new("hc_relic_ship");
    public const string RelicTakenFlag = "relic_taken";

    static EventsState State(Run run) => run.State.Events;

    /// <summary>Picks the relic sector once per run, from the sim random source.</summary>
    internal static void OnNewRun(Run run)
    {
        var t = run.T.Events;
        int last = run.Steps - 1;
        // Exactly one draw in every run: Rand.Int32 draws nothing when only one sector fits, and every later roll of the run would then
        // depend on the run length and on RelicEnabled.
        uint roll = run.Game.Sim.Rand.UInt32();
        int first = Math.Max(1, t.RelicMinSector);
        State(run).RelicSector = t.RelicEnabled && last >= first ? first + (int)((ulong)roll * (uint)(last - first + 1) >> 32) : -1;
        Log.Info($"relic ship sector: {State(run).RelicSector}");
    }

    internal static void OnSystemEntered(Run run, bool firstVisit)
    {
        var s = State(run);
        if (!firstVisit || s.RelicSpawned || s.RelicSector < 0 || run.State.SectorIndex != s.RelicSector) return;
        SpawnRelic(run, run.Game.Sim);
    }

    /// <summary>Spawns the relic ship 5,000 to 8,000 from the first player ship (spec 2240). Public for the autotest.</summary>
    public static void SpawnRelic(Run run, SimRoot sim)
    {
        var at = SimQueries.AnchorShip(sim)?.DetWorldCenter ?? throw new InvalidOperationException("no human ships to place the relic near");
        Slots.Relic.Ship.Spawn(sim, sim.Rand, at);
        State(run).RelicSpawned = true;
        Log.Info($"relic ship spawned in sector {run.State.SectorIndex}");
    }

    /// <summary>
    /// The relic's location and hull radius, live or in stasis (radius 0 there). It has junk allegiance, so SimQueries.TaggedShips,
    /// which leaves out wrecks, cannot find it once it is live. It can be in stasis at message range.
    /// </summary>
    public static List<(Halfling.Geometry.Vector2 Location, float Radius)> RelicLocations(SimRoot sim)
    {
        var result = new List<(Halfling.Geometry.Vector2, float)>();
        foreach (var ship in sim.Ships.Where(sh => sh.HasTag(RelicTag)).OrderBy(sh => sh.UniqueID)) result.Add((ship.DetWorldCenter, ship.WorldBoundingRadius));
        foreach (var st in sim.Stasis.Where(st => st.HasTag(RelicTag)).OrderBy(st => st.ReservedObjectID)) result.Add((st.Location, 0f));
        return result;
    }

    /// <summary>Proximity checks for the relic. Runs in the sim tick, twice a game second.</summary>
    internal static void Check(Run run, SimRoot sim)
    {
        var s = State(run);
        var ships = sim.Ships.HumanPlayerSignificantShips.ToList();
        if (ships.Count == 0) return;
        var t = run.T.Events;

        foreach (var (location, radius) in RelicLocations(sim))
        {
            if (s.Flags.Contains(RelicTakenFlag)) break;
            float d = ships.Min(h => h.DetWorldCenter.DistanceTo(location) - h.WorldBoundingRadius) - radius;
            if (!s.RelicMessaged && d <= t.RelicMessageDistance)
            {
                s.RelicMessaged = true;
                EventText.ShowRelicMessage(run.Game);
            }
            // The event opens on the way in. While another page waits, it waits too; a hail that nobody has open does not hold it (spec S22-1). Leaving and coming back opens it again.
            if (d > t.RelicBoardDistance) s.RelicInside = false;
            else if (!s.RelicInside && EventRunner.PageFits(run, sim))
            {
                s.RelicInside = true;
                EventRunner.TriggerUnlimited(run, sim, EventTrigger.Relic, 1f);
            }
        }
    }
}
