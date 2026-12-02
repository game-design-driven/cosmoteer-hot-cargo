using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Ships;
using Cosmoteer.Ships.AI;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Stasis;
using Cosmoteer.Generators.Simulation;
using Halfling;
using Halfling.Geometry;
using HotCargo.Core;

namespace HotCargo.Missions.Mechanics;

/// <summary>Ship picks and spawn points for waves that C# spawns in the sim tick.</summary>
internal static class WaveSpawns
{
    /// <summary>
    /// Spawns <paramref name="count"/> ships of the tags at the tier, <paramref name="minDistance"/> to <paramref name="maxDistance"/> from the
    /// center near the direction, on one allegiance, with the spawn tag. Each ship jumps in and attacks around the center (Normal AI, origin at
    /// the center). Sim tick only (sim.Rand).
    /// </summary>
    public static void Spawn(SimRoot sim, Vector2 center, float direction, int count, int shipTier, string[] shipTags, int allegiance, ID<SimObjectSpawner> tag,
        float minDistance = 1800f, float maxDistance = 2400f) =>
        Spawn(sim, center, direction, count, shipTier, shipTags, allegiance, [tag], minDistance, maxDistance);

    /// <summary>
    /// Spec 334, 1882: a wave of <paramref name="ships"/> (scaled for co-op), capped so that at most <paramref name="maxLive"/> (scaled) live
    /// ships of the allegiance are in the sim after it, at the tier, with the spawn tags. Returns how many ships it spawned. Sim tick only.
    /// </summary>
    /// <param name="pick">How a tier without a ship of the tags picks another tier.</param>
    /// <param name="runner">The ships get the module-less AI (<see cref="MinerShip.AiId"/>): only move orders fly them.</param>
    /// <param name="picked">Gets the built-in ship of each spawned ship, in spawn order.</param>
    public static int SpawnCapped(SimRoot sim, Vector2 center, float direction, int ships, int maxLive, int shipTier, string[] shipTags, int allegiance,
        ID<SimObjectSpawner>[] spawnTags, float minDistance, float maxDistance, TierPick pick = TierPick.Lower, bool runner = false, List<BuiltinShipRules>? picked = null)
    {
        int live = Enumerable.Range(0, sim.Ships.Count).Count(i => sim.Ships[i] is { IsJunk: false } ship && ship.Metadata.PlayerIndex == allegiance);
        int count = Math.Clamp(Scaling.EnemyScale.FightCount(ships, sim), 0, Math.Max(0, Scaling.EnemyScale.FightCap(maxLive, sim) - live));
        Spawn(sim, center, direction, count, shipTier, shipTags, allegiance, spawnTags, minDistance, maxDistance, pick, runner, picked);
        Log.Info($"wave: {count} tier-{shipTier} ships ({live} of its allegiance still live) at {center}");
        return count;
    }

    static void Spawn(SimRoot sim, Vector2 center, float direction, int count, int shipTier, string[] shipTags, int allegiance, ID<SimObjectSpawner>[] spawnTags,
        float minDistance, float maxDistance, TierPick pick = TierPick.Lower, bool runner = false, List<BuiltinShipRules>? picked = null)
    {
        var tags = shipTags.Select(s => new ID<BuiltinShipTag>(s)).ToArray();
        for (int i = 0; i < count; i++)
        {
            BuiltinShipRules ship = pick switch
            {
                TierPick.Lower => PickShip(sim, tags, shipTier),
                TierPick.Near => PickShipNearTier(sim, tags, shipTier),
                _ => throw new ArgumentOutOfRangeException(nameof(pick), pick, null),
            };
            picked?.Add(ship);
            Vector2 loc = Location(sim, center, direction, minDistance, maxDistance);
            var spawner = new StasisShipSpawner(sim, ship.ID, loc, SpawnedShipFeatures.None, sim.Rand.UInt64(), [.. spawnTags])
            {
                AI = runner ? MinerShip.AiId : new ID<ShipAIRules>("Normal"),
                AIParameters = runner ? new AIParameters { ChanceToConsiderSurrenderingToPlayer = 0f } : new AIParameters
                {
                    PatrolOrigin = center,
                    PatrolRadius = 300f,
                    TargetAcquireRangeFromOrigin = 3000f,
                    TargetUnacquireRangeFromOrigin = 4500f,
                    ChanceToConsiderSurrenderingToPlayer = 0f,
                },
                Direction = loc.DirectionTo(in center),
                ObjectAllegiance = allegiance,
            };
            spawner.Spawn(sim);
            var spawned = sim.Ships[spawner.ReservedObjectID] ?? throw new InvalidOperationException($"wave ship {ship.ID} did not spawn");
            _ = spawned.Renderer.AnimateFtlJumpIn(spawned.WorldFlightDirection);
        }
    }

    /// <summary>A random built-in ship with the tags at the tier, or the nearest lower tier that has one.</summary>
    public static BuiltinShipRules PickShip(SimRoot sim, ID<BuiltinShipTag>[] tags, int tier)
    {
        for (int wanted = Math.Max(1, tier); wanted >= 1; wanted--)
            if (GameApp.Rules.BuiltinShips.GetRandomMatchingShip(sim.Rand, null, new Range<int>(wanted, wanted), null, tags) is { } ship)
                return ship;
        throw new InvalidOperationException($"no built-in ship with tags [{string.Join(", ", tags)}] at tier {tier} or below");
    }

    /// <summary>
    /// A random built-in ship with the tags at the tier, else at the nearest tier that has one, lower first. Vanilla trade ships start above
    /// tier 1, so a downward search alone (<see cref="PickShip"/>) finds none early in a run. Sim tick only (sim.Rand).
    /// </summary>
    public static BuiltinShipRules PickShipNearTier(SimRoot sim, ID<BuiltinShipTag>[] tags, int tier)
    {
        for (int step = 0; step <= GameData.TierCount; step++)
            foreach (int wanted in step == 0 ? [tier] : new[] { tier - step, tier + step })
                if (wanted >= 1 && GameApp.Rules.BuiltinShips.GetRandomMatchingShip(sim.Rand, null, new Range<int>(wanted, wanted), null, tags) is { } ship)
                    return ship;
        throw new InvalidOperationException($"no built-in ship with tags [{string.Join(", ", tags)}] at any tier");
    }

    /// <summary>A point at a random distance in [min, max] from center, near the direction. Same sun check as police spawns.</summary>
    public static Vector2 Location(SimRoot sim, Vector2 center, float direction, float min, float max)
    {
        var wanted = GameApp.Rules.CareerMode.Wanted;
        Vector2 loc = center;
        for (int tries = 0; tries < 100; tries++)
        {
            float angle = direction + sim.Rand.Single(new Range<float>(-0.6f, 0.6f));
            loc = center + Vector2.FromAngle(angle) * sim.Rand.Single(new Range<float>(min, max));
            if (!sim.ShouldAIAvoidLocation(loc, wanted.PoliceSpawnAvoidableDoodadTags, wanted.PoliceSpawnAvoidableDoodadBuffer)) break;
        }
        return loc;
    }
}

/// <summary>How a wave picks a ship tier when its tier has no ship of the tags.</summary>
internal enum TierPick
{
    /// <summary>The nearest lower tier.</summary>
    Lower,
    /// <summary>The nearest tier, lower first, then higher (vanilla trade hulls start above tier 1).</summary>
    Near,
}
