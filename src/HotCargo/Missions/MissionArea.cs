using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Ships.Special;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Stasis;
using Halfling.Geometry;
using HotCargo.Content.Escorts;
using HotCargo.Core;

namespace HotCargo.Missions;

/// <summary>
/// Entry point of the Missions area (spec section 11). Mission content is rules (mod/missions); the C# part is
/// the custom reward types, escort mechanics, and spawner helpers.
/// </summary>
public static class MissionArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, _) => MissionTunables.Validate(t.Missions));
        MissionMarkers.Register();
        // Spec 2600: content can name the Ore Tender and the Blind Courier; both fly for a faction, so one copy per faction.
        ShipDesigns.Add(() =>
        [
            new("Ore Tender", "hc_ore_tender", "hc_ore_tender", Mechanics.MinerShip.Layout, PerFaction: true, Mechanics.MinerShip.Decorate),
            new("Courier", "hc_courier", "hc_courier", CourierShip.Layout, PerFaction: true),
        ]);
        Mayday.Register();
        Ui.CommsHail.Providers.Add(EscortHail.Instance);
        SharedChoice.SharedChoices.Register(EscortHail.Instance);
        MissionAutotest.Register();
        PaceAutotest.Register();
        AggroAutotest.Register();
        MissionPayCheck.Register();
    }

    /// <summary>
    /// Mission tunables for code that runs in a game. The first system of a new career generates before the run starts,
    /// so it reads the tunables file like Run.Start does. Multiplayer uses the defaults there, like Run.Start.
    /// </summary>
    internal static MissionTunables TunablesFor(GameRoot game) =>
        Run.Current is { } run && run.Game == game ? run.T.Missions
        : TunablesFile.ForNewGame(game).Missions;

    /// <summary>All offered missions in the current system: every station list, the system list and the galaxy list.</summary>
    internal static IEnumerable<Mission> Offers(SimRoot sim)
    {
        foreach (MetaSpaceStation station in SpaceStation.GetStations(sim, onlyOperating: false))
            foreach (Mission m in station.GetProvidedMissions() ?? new MissionList())
                yield return m;
        foreach (Mission m in ((CareerSimModeManager)sim.Mode).SimGlobalAvailableMissions) yield return m;
        foreach (Mission m in ((CareerGameModeManager)sim.RequireGame().Mode).GameGlobalAvailableMissions) yield return m;
    }

    /// <summary>
    /// Spawn tags of the objects that already exist, with their IDs.
    /// SimulationGenerator's addExistingSpawnTags leaves out the IDs of objects in stasis, and missions that spawn at a station need them.
    /// </summary>
    internal static SpawnedObjectCollection ExistingSpawnTags(SimRoot sim)
    {
        var objects = new SpawnedObjectCollection();
        void Add(HashSet<ID<SimObjectSpawner>>? tags, SimSpawner.SpawnedObject so)
        {
            foreach (var tag in tags ?? [])
            {
                if (!objects.TryGetValue(tag, out var list)) objects.Add(tag, list = []);
                list.Add(so);
            }
        }
        for (int i = 0; i < sim.Ships.Count; i++) Add(sim.Ships[i].Tags, new(sim.Ships[i], null, null));
        foreach (StasisSpawner s in sim.Stasis.OrderBy(s => s.ReservedObjectID))
        {
            var tags = s is StasisDoodadSpawner d ? d.Tags : SimQueries.StasisTags(s);
            Add(tags, new(new Circle(s.Location, 0f), s.ReservedObjectID, s, playerIndex: s.ObjectAllegiance));
        }
        foreach (var d in sim.Doodads) Add(d.Tags, new(new Circle(d.Location, d.Rules.SpawnRadius), d.UniqueID));
        return objects;
    }

    internal static IEnumerable<SimSpawner> AllSpawners(IEnumerable<SimSpawner> roots)
    {
        foreach (SimSpawner s in roots)
        {
            yield return s;
            if (s is SimObjectSpawner { SubSpawners: { } subs })
                foreach (SimSpawner sub in AllSpawners(subs)) yield return sub;
        }
    }
}
