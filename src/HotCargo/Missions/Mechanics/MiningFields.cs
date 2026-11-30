using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Resources;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Cosmoteer.Simulation.Stasis;
using Halfling.Geometry;
using HotCargo.Autonomy;
using HotCargo.Core;

namespace HotCargo.Missions.Mechanics;

/// <summary>
/// Spec 1860, 137: the asteroid fields where a civilian miner can work (the Mining Escort and Claim Jumpers): an asteroid field POI with
/// ore, none of its own hostile ships inside it, and no part in a sun's heat zone.
/// </summary>
internal static class MiningFields
{
    /// <summary>
    /// The fields among the POIs with the field tag, nearest to <paramref name="near"/> first. Only POIs of type fieldPoi count: vanilla tags
    /// its ship graveyards (75 to 100 junk wrecks) with asteroid_field_poi too. skipped: the POIs left out for their type.
    /// </summary>
    internal static List<Circle> Fields(SimRoot sim, SpawnedObjectCollection objects, ID<SimObjectSpawner> fieldTag, ID<DoodadRules> fieldPoi, Vector2 near, out int skipped)
    {
        var pois = objects.TryGetValue(fieldTag, out var list) ? list.Select(f => (Spawned: f, Poi: PoiOf(sim, f))).ToList() : [];
        var fields = pois.Where(f => f.Poi.Rules.ID == fieldPoi).Select(f => new Circle(f.Spawned.Location.Center, f.Poi.WorldUniformScale))
            .OrderBy(c => c.Center.DistanceTo(near)).ToList();
        skipped = pois.Count - fields.Count;
        return fields;
    }

    /// <summary>
    /// The POI of a field. Its world scale is the field's radius (vanilla AsteroidField/Radius, the POI's ScaleFactor); the game draws and
    /// explores the POI with the same circle.
    /// </summary>
    static POIDoodad PoiOf(SimRoot sim, SimSpawner.SpawnedObject field)
    {
        var poi = field.UniqueID is { } id ? sim.Doodads[id] as POIDoodad : null;
        if (poi is null) throw new InvalidOperationException($"field {field.UniqueID} at {field.Location.Center} is no live POI doodad");
        if (!(poi.WorldUniformScale > 0f)) throw new InvalidOperationException($"field POI {poi.UniqueID} ({poi.Rules.ID}) has no size");
        return poi;
    }

    /// <summary>
    /// The ship spawn tags of the field POI's own spawner group: every ship spawner in a rules group that also spawns a POI of type
    /// fieldPoi (vanilla AsteroidFieldWithMaybePirates: its pirates and platforms). Only ships with one of these tags block a field;
    /// wanderers and station defenses that pass by do not.
    /// </summary>
    internal static HashSet<ID<SimObjectSpawner>> OwnShipTags(SimRoot sim, ID<DoodadRules> fieldPoi)
    {
        var tags = new HashSet<ID<SimObjectSpawner>>();
        foreach (var group in MissionArea.AllSpawners(((CareerSimModeManager)sim.Mode).SectorType.SystemGenerator.Spawners).OfType<SimObjectSpawner>())
            if (group.SubSpawners is { } subs && subs.OfType<DoodadSpawner>().Any(d => d.DoodadTypes.Any(t => t.Type == fieldPoi)))
                foreach (var ships in MissionArea.AllSpawners(subs).OfType<ShipSpawner>()) tags.UnionWith(ships.Tags ?? []);
        return tags;
    }

    /// <summary>
    /// The first field (nearest first) that has ore, none of its own hostile ships inside it (ownShipTags), and no part in a sun's heat zone.
    /// Vanilla puts pirates or defense platforms in most fields (sysgen_asteroids.rules); a civilian miner avoids them.
    /// </summary>
    internal static (Circle Area, ID<ResourceRules> Ore)? Pick(SimRoot sim, IEnumerable<Circle> fieldsNearestFirst, IReadOnlySet<ID<SimObjectSpawner>> ownShipTags)
    {
        var suns = Worlds.HeatZone.Suns(sim);
        var rejected = new List<string>();
        foreach (var area in fieldsNearestFirst)
        {
            string? why = Worlds.HeatZone.Touches(suns, area) ? "sun heat" : HostileIn(sim, area, ownShipTags) is { } hostile ? $"hostile {hostile}" : null;
            if (why is null && Ore(sim, area) is { } ore) return (area, ore);
            rejected.Add($"{area.Center} r{area.Radius:0}: {why ?? "no ore"}");
        }
        Log.Info($"mining field: none fits: [{string.Join("; ", rejected)}]");
        return null;
    }

    /// <summary>
    /// The most common ore of the asteroids in the area, live or in stasis; ties go to the lower resource ID. Null when there is none.
    /// A live asteroid counts once for each ore that its parts hold.
    /// </summary>
    internal static ID<ResourceRules>? Ore(SimRoot sim, Circle area)
    {
        var (center, radius) = (area.Center, area.Radius);
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Count(string ore) => counts[ore] = counts.GetValueOrDefault(ore) + 1;
        for (int i = 0; i < sim.Ships.Count; i++)
        {
            var s = sim.Ships[i];
            if (!s.Rules.IsAsteroid || s.DetWorldCenter.DistanceTo(center) > radius) continue;
            foreach (var ore in s.Parts.SelectMany(p => p.Rules.Resources).Select(r => r.Type.ToString()).Distinct()) Count(ore);
        }
        foreach (var sp in sim.Stasis.OfType<StasisDoodadSpawner>())
            if (sp.Location.DistanceTo(center) <= radius && AutonomyModel.OreOfDoodad(sp.DoodadID.ToString()) is { } ore
                && GameApp.Rules.HasResourceRules(new ID<ResourceRules>(ore)))
                Count(ore);
        return counts.Count == 0 ? null : new ID<ResourceRules>(counts.MaxBy(kv => kv.Value).Key);
    }

    /// <summary>
    /// One of the field's own ships (a spawn tag in ownShipTags) in the area, live or in stasis, that is an enemy of the human players: its
    /// name and distance, or null.
    /// </summary>
    static string? HostileIn(SimRoot sim, Circle area, IReadOnlySet<ID<SimObjectSpawner>> ownShipTags)
    {
        var (center, radius) = (area.Center, area.Radius);
        var humans = sim.RequireGame().HumanPlayersIndexes;
        bool Hostile(int playerIndex) => humans.Any(h => sim.Mode.AreEnemies(playerIndex, h));
        bool Own(HashSet<ID<SimObjectSpawner>>? tags) => tags is not null && tags.Overlaps(ownShipTags);
        for (int i = 0; i < sim.Ships.Count; i++)
            if (sim.Ships[i] is { IsJunk: false } s && Own(s.Tags) && s.DetWorldCenter.DistanceTo(center) <= radius && Hostile(s.Metadata.PlayerIndex))
                return $"{s.Metadata.PlainShipName} at {s.DetWorldCenter.DistanceTo(center):0}";
        return sim.Stasis.OfType<StasisShipSpawner>().FirstOrDefault(s => Own(s.Tags) && s.Location.DistanceTo(center) <= radius && Hostile(s.ObjectAllegiance)) is { } st
            ? $"{st.ObjectName} [{string.Join(" ", st.Tags ?? [])}] at {st.Location.DistanceTo(center):0} (stasis)" : null;
    }
}
