using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Localization;
using Cosmoteer.Game;
using Halfling;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling.Geometry;
using Halfling.Random;
using HotCargo.Core;
using HotCargo.Missions.Mechanics;

namespace HotCargo.Content;

/// <summary>Spec 1860, 1868: the C# part of the field and miner spawns (<see cref="FieldSpawn"/>, <see cref="MinerSpawn"/>).</summary>
internal static class ContentMining
{
    /// <summary>Tests (ms_field_skip_gap_<type>): POIs with the field tag that the last field pick skipped for their POI type.</summary>
    internal static int LastSkippedPois { get; private set; } // static-state: autotest diagnostic count

    /// <summary>Spec 1860: the nearest field to the place that has ore, no hostile ship of its own group and no sun heat; null when none has.</summary>
    internal static (Circle Area, ID<ResourceRules> Ore)? PickField(SimRoot sim, SpawnedObjectCollection objects, FieldSpawn field, Vector2 near)
    {
        var poi = new ID<DoodadRules>(field.FieldPoi.Value);
        var fields = MiningFields.Fields(sim, objects, new ID<SimObjectSpawner>(field.FieldTag.Value), poi, near, out int skipped);
        LastSkippedPois = skipped;
        if (MiningFields.Pick(sim, fields, MiningFields.OwnShipTags(sim, poi)) is { } picked) return picked;
        Log.Info($"content field: none of {fields.Count} asteroid fields has ore, no hostile ship and no sun heat");
        return null;
    }

    /// <summary>The field of a field spawn's state as a circle, and its ore.</summary>
    internal static (Circle Area, ID<ResourceRules> Ore) FieldOf(ContentObjective.SpawnState field) =>
        field.Radius > 0f && field.Ore is { } ore ? (new Circle(field.Location, field.Radius), new ID<ResourceRules>(ore))
            : throw new InvalidOperationException($"the spawn {field.Spawn} is no field: it has no radius or no ore");

    /// <summary>The ore's text icon and plural name, as the HUD shows it.</summary>
    internal static string OreText(ID<ResourceRules> id)
    {
        var ore = id.GetResourceRules();
        return ore.TextIconXml + " " + ore.GetPluralName();
    }

    /// <summary>Spec 1868: the Ore Tender of the station's faction at its start. Offer creation only (the offer's rand).</summary>
    internal static Ship SpawnMiner(SimRoot sim, Rand rand, MinerSpawn miner, SimSpawner.SpawnedObject station, ContentObjective.SpawnState field)
    {
        ObjectID stationId = station.UniqueID ?? throw new InvalidOperationException($"the miner's station at {station.Location.Center} has no ID");
        var faction = MinerShip.StationFaction(sim, stationId)
            ?? throw new InvalidOperationException($"the miner's station {stationId} has no faction; the faction check comes first");
        var (area, _) = FieldOf(field);
        var t = ContentRuntime.TunablesFor(sim.RequireGame());
        Vector2 home = station.Location.Center;
        return miner.Start switch
        {
            // On a spot that no ship, rock in stasis or sun heat blocks.
            FieldEdgeStart edge => MinerShip.Spawn(sim, rand, faction,
                radius => SimQueries.ClearSpotNear(sim, area.Center + Vector2.FromAngle(area.Center.DirectionTo(home)) * (area.Radius + edge.Gap(t) + radius), 0f, radius),
                home.DirectionTo(area.Center)),
            NearStationStart near => MinerShip.Spawn(sim, rand, faction, StartNear(rand, home, near.Min(t), near.Max(t)), rand.Direction()),
            _ => throw new InvalidOperationException($"the miner start {miner.Start.GetType().Name} has no runtime"),
        };
    }

    /// <summary>The start draws before the facing, as the Mining Escort spawner did.</summary>
    static Func<float, Vector2> StartNear(Rand rand, Vector2 home, float min, float max)
    {
        Vector2 at = home + Vector2.FromAngle(rand.Direction()) * rand.Single(new Range<float>(min, max));
        return _ => at;
    }
}
