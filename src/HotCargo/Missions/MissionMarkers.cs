using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling.Geometry;
using HotCargo.Core;

namespace HotCargo.Missions;

/// <summary>
/// Spec 2702: a Hot Cargo objective in which the players keep a ship or a place alive (the hold-outs, Claim Jumpers, Hold the Pass).
/// A job of this kind that the players leave behind brings the "they blame you" news (Settle).
/// </summary>
internal interface IGuardJob
{
    /// <summary>False while the objective guards nothing (a content track whose running step guards nothing).</summary>
    bool Guards => true;
}

/// <summary>Spec 1103: an objective that knows whether it failed because it lost its ship, its target or its item (a chain's "lost").</summary>
internal interface ITargetLoss
{
    bool TargetLost { get; }
}

/// <summary>A Hot Cargo objective that owns target area markers: they exist for this objective and go with its mission.</summary>
internal interface IMissionMarkers
{
    /// <summary>Markers that the objective owns, of any kind (a target area, the escort's alone ring).</summary>
    IEnumerable<ObjectID> MarkerIds { get; }

    /// <summary>Objects of the world that the mission names but does not own (a belt pass ring that a vanilla defeat shows). They never go.</summary>
    IEnumerable<ObjectID> WorldIds => [];
}

/// <summary>
/// Spec 996: a mission's target area markers go when the objective that owns them ends (completed or failed), even while the mission
/// waits for its pay, and at the latest when the mission leaves the log (completed, failed or abandoned).
/// Vanilla removes a bounty marker only when its ships die (AutoRemoveWhenTagDestroyed), so an abandoned bounty kept its marker too.
/// Runs from the mission log's MissionRemoved event, which every client gets at the same sim step (like ChainRunner).
/// Markers in another system cannot go at once (object IDs belong to one system): the run remembers them, and the next arrival in
/// that system removes them (spec 2250).
/// </summary>
internal static class MissionMarkers
{
    internal static readonly ID<DoodadRules> TargetArea = new("cosmoteer.poi_target_area");
    static MissionList? _watched; // static-state: current run MissionList subscription, reattached on GameStarted

    internal static void Register()
    {
        Run.Hooks.GameStarted += OnGameStarted;
        Run.Hooks.Tick += (run, sim, _) =>
        {
            Watch(run);
            Errors.Guard("mission markers sweep", () => Sweep(run, sim));
            Errors.Guard("mission markers withdrawn offers", () => SweepWithdrawn(run, sim));
            Errors.Guard("mission area rings", () => SyncAreaRings(run, sim));
        };
        Run.Hooks.SystemEntered += (run, _) => Errors.Guard("mission markers arrival", () => OnSystemEntered(run));
    }

    static void OnGameStarted(Run run)
    {
        Withdrawn.Clear();
        Watch(run);
    }

    /// <summary>
    /// The markers that the objectives of a mission own: the POIs that vanilla objectives name (<see cref="VanillaPois"/>) and the markers
    /// of Hot Cargo objectives. A map ring that a mission only uses (a belt pass for Hold the Pass) is not in the list.
    /// </summary>
    internal static IEnumerable<ObjectID> Of(Mission m) => Objectives(m).SelectMany(OwnedBy).Concat(RingOf(m)).Except(WorldOf(m));

    /// <summary>The markers that the objectives still in progress own. An ended objective's markers go (spec 996).</summary>
    internal static IEnumerable<ObjectID> LiveOf(Mission m) =>
        m.Completion == CompletionState.InProgress
            ? Objectives(m).Where(o => o.Completion == CompletionState.InProgress).SelectMany(OwnedBy).Concat(RingOf(m)).Except(WorldOf(m)) : [];

    /// <summary>The objects of the world that the mission names (<see cref="IMissionMarkers.WorldIds"/>).</summary>
    static HashSet<ObjectID> WorldOf(Mission m) => [.. Objectives(m).OfType<IMissionMarkers>().SelectMany(o => o.WorldIds)];

    /// <summary>
    /// Spec 2293: the shared map ring of the mission, when it has one. Only a mission in the log has a ring. An offer never owns one,
    /// also when it briefly has the ID of a mission in the log (content offers get a new ID at the accept).
    /// </summary>
    static IEnumerable<ObjectID> RingOf(Mission m) =>
        Run.Current is { } run && run.State.AreaRings.TryGetValue(m.MissionID, out var ring) && run.Mode.Missions.Any(x => ReferenceEquals(x, m)) ? [ring.Ring] : [];

    static List<Objective> Objectives(Mission m)
    {
        var objectives = new List<Objective>();
        m.GetObjectives(objectives);
        return objectives;
    }

    internal static IEnumerable<ObjectID> OwnedBy(Objective o) => Named(o).Select(n => n.Id);

    /// <summary>
    /// The markers that an objective names. Own: a Hot Cargo objective owns it, so it goes with its owner whatever its kind. Else a vanilla
    /// objective names it, and only a target area marker goes: a vanilla objective can also name an object of the world (the Fleet Assault
    /// names a poi_unknown). Limit: revisit when no rules mission is left (spec 2697 batch 11), so every mission says what it owns.
    /// </summary>
    static IEnumerable<(ObjectID Id, bool Own)> Named(Objective o)
    {
        foreach (var get in VanillaPois(o.GetType()))
            if (get(o) is { } id) yield return (id, false);
        if (o is IMissionMarkers own)
            foreach (var marker in own.MarkerIds) yield return (marker, true);
    }

    static bool Removable(POIDoodad poi, bool own) => own || poi.Rules.ID == TargetArea;

    /// <summary>
    /// C4: removes markers that their Hot Cargo owner drops now (a step that ended). Markers of another system wait for the next arrival
    /// there (spec 2250). Sim code only.
    /// </summary>
    internal static void Drop(GameRoot game, ObjectID node, IEnumerable<ObjectID> ids)
    {
        var list = ids.ToList();
        if (list.Count == 0) return;
        var run = Run.Current is { } r && r.Game == game ? r : throw new InvalidOperationException("markers drop only in a run");
        if (game.Sim is { } sim && sim.NodeId().Equals(node))
        {
            foreach (var id in list)
                if (sim.Doodads[id] is POIDoodad poi) sim.Doodads.Remove(poi, dispose: true);
            return;
        }
        if (!run.State.DroppedMarkers.TryGetValue(node, out var set)) run.State.DroppedMarkers[node] = set = [];
        set.UnionWith(list);
    }

    static readonly Dictionary<Type, Func<Objective, ObjectID?>[]> PoiGetters = []; // static-state: process-lifetime reflection cache keyed by Type

    /// <summary>
    /// The POIs that a vanilla objective type names, read from the type: every public ObjectID? property named ...DoodadID (POIDoodadID of
    /// DefeatShips, ProtectShips, GotoShip, ReceiveRewards) and every ObjectiveTargetDoodad&lt;POIDoodad&gt; property (SuggestedCollectionPOI
    /// of DeliverResources: the Salvage Race ring). Hot Cargo objectives name theirs with <see cref="IMissionMarkers"/>.
    /// </summary>
    static Func<Objective, ObjectID?>[] VanillaPois(Type type)
    {
        lock (PoiGetters)
        {
            if (PoiGetters.TryGetValue(type, out var cached)) return cached;
            var getters = type.Assembly != typeof(Objective).Assembly ? [] : type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                .Select<System.Reflection.PropertyInfo, Func<Objective, ObjectID?>?>(p =>
                    p.PropertyType == typeof(ObjectID?) && p.Name.EndsWith("DoodadID", StringComparison.Ordinal) ? o => (ObjectID?)p.GetValue(o)
                    : p.PropertyType == typeof(ObjectiveTargetDoodad<POIDoodad>) ? o => (p.GetValue(o) as ObjectiveTargetDoodad<POIDoodad>)?.DoodadID
                    : null)
                .OfType<Func<Objective, ObjectID?>>().ToArray();
            return PoiGetters[type] = getters;
        }
    }

    /// <summary>
    /// Spec 996, sim tick: removes the target area markers of objectives that ended in missions still in the log (a kill done, the mission
    /// waits for its pay; or the whole mission ended and still shows), unless an objective in progress or an offer owns them too. Markers
    /// of another system are not in this sim; they go here on the next arrival, since the objective stays ended.
    /// </summary>
    static void Sweep(Run run, SimRoot sim)
    {
        List<(Mission Mission, ObjectID Id)>? ended = null;
        ObjectID here = sim.NodeId();
        foreach (Mission m in run.Mode.Missions)
        {
            bool missionEnded = m.Completion != CompletionState.InProgress;
            HashSet<ObjectID>? world = null;
            foreach (var o in Objectives(m))
            {
                if (!missionEnded && o.Completion == CompletionState.InProgress) continue;
                // Object IDs belong to one system: an objective of another system has no marker here.
                if (o.GetFirstMapNode(run.Game) is { } node && !node.UniqueID.Equals(here)) continue;
                foreach (var (id, own) in Named(o))
                    if (sim.Doodads[id] is POIDoodad poi && Removable(poi, own) && !(world ??= WorldOf(m)).Contains(id)) (ended ??= []).Add((m, id));
            }
        }
        if (ended is null) return;
        var live = run.Mode.Missions.SelectMany(LiveOf).Concat(Contracts.ContractBook.Offers(sim).SelectMany(o => Of(o.Mission))).ToHashSet();
        foreach (var (m, id) in ended.DistinctBy(e => e.Id).OrderBy(e => e.Id))
        {
            if (live.Contains(id) || sim.Doodads[id] is not POIDoodad poi) continue;
            sim.Doodads.Remove(poi, dispose: true);
            Log.Info($"mission {m.MetatypeID} {m.MissionID}: objective ended, marker {id} removed");
        }
    }

    /// <summary>Missions that left a list other than the mission log since the last tick: offers that the players took, or that went away.</summary>
    static readonly List<Mission> Withdrawn = []; // static-state: per-tick withdrawn offers queue, guarded by m.Game and cleared on GameStarted

    /// <summary>
    /// Spec 996: vanilla takes an offer out of its list when the offer expires (AIMissionProviderModule: Mission.CheckExpired, for example
    /// when its escort ship died). A taken offer moves into the log, and a provider that enters stasis moves its offers to another list.
    /// One tick later, an offer that is in neither the log nor an offer list went away, and its markers go with it.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(MissionList), nameof(MissionList.RemoveMission))]
    static class OfferRemoved
    {
        static void Postfix(MissionList __instance, Mission m)
        {
            if (Run.Current is { } run && ReferenceEquals(m.Game, run.Game) && !ReferenceEquals(__instance, run.Mode.Missions)) Withdrawn.Add(m);
        }
    }

    static void SweepWithdrawn(Run run, SimRoot sim)
    {
        if (Withdrawn.Count == 0) return;
        // Mission IDs are unique only within one MissionList. A different offer can reuse a withdrawn ID.
        var gone = Withdrawn.Distinct<Mission>(ReferenceEqualityComparer.Instance).ToList();
        Withdrawn.Clear();
        var offered = Contracts.ContractBook.Offers(sim).Select(o => o.Mission).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var m in gone.Where(m => !run.Mode.Missions.ContainsMission(m) && !offered.Contains(m)).OrderBy(m => m.MissionID))
        {
            Log.Info($"mission {m.MetatypeID} {m.MissionID}: offer withdrawn (expired {m.CheckExpired()})");
            RemoveOf(run, sim, m, "offer withdrawn");
        }
    }

    /// <summary>Subscribes to the mission log of the current run. A new or loaded game has a new log.</summary>
    static void Watch(Run run)
    {
        if (_watched == run.Mode.Missions) return;
        if (_watched is not null) _watched.MissionRemoved -= _missionRemoved;
        _watched = run.Mode.Missions;
        _watched.MissionRemoved += _missionRemoved ??= Errors.Guarded<Mission>("mission markers", OnMissionRemoved);
    }

    static EventHandler<Mission>? _missionRemoved;

    static void OnMissionRemoved(object? sender, Mission m)
    {
        if (Run.Current is not { } run || !ReferenceEquals(sender, run.Mode.Missions) || run.Game.Sim is not { } sim) return;
        RemoveOf(run, sim, m, "left the log");
        Remember(run, sim, m);
    }

    /// <summary>
    /// Spec 2250: the markers of a mission that ended while its objectives are in another system. An objective's markers lie in its
    /// first map node; the next arrival there removes them.
    /// </summary>
    static void Remember(Run run, SimRoot sim, Mission m)
    {
        ObjectID here = sim.NodeId();
        var world = WorldOf(m);
        foreach (var o in Objectives(m))
        {
            var named = Named(o).Where(n => !world.Contains(n.Id)).ToList();
            if (named.Count == 0 || o.GetFirstMapNode(run.Game)?.UniqueID is not { } node || node.Equals(here)) continue;
            // Own markers go whatever their kind (DroppedMarkers); a marker that a vanilla objective names goes only as a target area.
            foreach (var (markers, own) in new[] { (run.State.EndedMarkers, false), (run.State.DroppedMarkers, true) })
            {
                if (!markers.TryGetValue(node, out var set)) markers[node] = set = [];
                set.UnionWith(named.Where(n => n.Own == own).Select(n => n.Id));
            }
            Log.Info($"mission {m.MetatypeID} {m.MissionID} left the log in another system: {named.Count} markers wait for the next arrival there");
        }
    }

    /// <summary>
    /// Spec 2250: removes the remembered markers of this system, unless a mission in progress or an offer owns them now.
    /// Spec 2293: the area rings stay in the system that the players left. They wait there like the markers of an ended mission, and
    /// the next update puts new rings in this system.
    /// </summary>
    static void OnSystemEntered(Run run)
    {
        if (run.Game.Sim is not { } sim) return;
        foreach (var ring in run.State.AreaRings.Values.OrderBy(r => r.Ring))
        {
            if (!run.State.EndedMarkers.TryGetValue(ring.Node, out var waiting)) run.State.EndedMarkers[ring.Node] = waiting = [];
            waiting.Add(ring.Ring);
        }
        run.State.AreaRings.Clear();
        run.State.AreaRingsNext = 0;
        bool ended = run.State.EndedMarkers.Remove(sim.NodeId(), out var vanilla), dropped = run.State.DroppedMarkers.Remove(sim.NodeId(), out var own);
        if (!ended && !dropped) return;
        var owned = run.Mode.Missions.Where(o => o.Completion == CompletionState.InProgress)
            .Concat(Contracts.ContractBook.Offers(sim).Select(o => o.Mission)).SelectMany(Of).ToHashSet();
        foreach (var (id, isOwn) in (vanilla ?? []).Select(id => (id, false)).Concat((own ?? []).Select(id => (id, true))).OrderBy(x => x.id))
        {
            if (owned.Contains(id) || sim.Doodads[id] is not POIDoodad poi || !Removable(poi, isOwn)) continue;
            sim.Doodads.Remove(poi, dispose: true);
            Log.Info($"arrival: marker {id} of an ended mission removed");
        }
    }

    /// <summary>
    /// Removes the markers of a mission that ended or of an offer that went away (a dismissed rival, spec 103), unless another mission
    /// in progress or offer owns them. Call it from sim code only.
    /// </summary>
    internal static void RemoveOf(Run run, SimRoot sim, Mission m, string why)
    {
        // Object IDs belong to one system: a marker of a mission in another system is not in this sim, so nothing goes.
        var others = run.Mode.Missions.Where(o => !ReferenceEquals(o, m) && o.Completion == CompletionState.InProgress)
            .Concat(Contracts.ContractBook.Offers(sim).Select(o => o.Mission).Where(o => !ReferenceEquals(o, m)))
            .SelectMany(Of).ToHashSet();
        var world = WorldOf(m);
        foreach (var (id, own) in Objectives(m).SelectMany(Named).Concat(RingOf(m).Select(r => (r, false))).OrderByDescending(n => n.Item2).DistinctBy(n => n.Item1))
        {
            if (world.Contains(id) || others.Contains(id) || sim.Doodads[id] is not POIDoodad poi || !Removable(poi, own)) continue;
            sim.Doodads.Remove(poi, dispose: true);
            Log.Info($"mission {m.MetatypeID} {m.MissionID} {why}: marker {id} removed");
        }
    }

    /// <summary>
    /// Spec 2293: the shared map ring. Vanilla draws a mission on the system map only through a target area marker that the mission
    /// names (Mission.IsPOIAssociated) or a ship on radar. <see cref="Objective.GetAreaLocation"/> draws nothing: vanilla only measures
    /// the distance to the nearest objective with it. So a Hot Cargo objective that has an area and owns no marker over it gets this ring.
    /// It follows the area of the mission's first active Hot Cargo objective in this system that no shown marker of the mission covers,
    /// and goes when there is none. Sim tick, once each game second (sim.Rand for a new ring), the same on every machine.
    /// Limit: one ring for each mission. Revisit when a mission has two active Hot Cargo objectives in two places that both need one.
    /// </summary>
    static void SyncAreaRings(Run run, SimRoot sim)
    {
        if (run.State.GameSeconds < run.State.AreaRingsNext) return;
        run.State.AreaRingsNext = run.State.GameSeconds + 1;
        SweepOrphans(run, sim);
        ObjectID here = sim.NodeId();
        var live = new HashSet<ObjectID>();
        foreach (Mission m in run.Mode.Missions)
        {
            if (m.Completion != CompletionState.InProgress) continue;
            live.Add(m.MissionID);
            run.State.AreaRings.TryGetValue(m.MissionID, out var ring);
            var area = AreaToMark(run.Game, sim, m, ring?.Ring);
            ObjectID? id = Ring(sim, ring?.Ring, area);
            if (id is { } placed) run.State.AreaRings[m.MissionID] = new AreaRingState { Node = here, Ring = placed };
            else if (ring is not null)
            {
                run.State.AreaRings.Remove(m.MissionID);
                Log.Info($"mission {m.MetatypeID} {m.MissionID}: area ring {ring.Ring} removed (no area to mark)");
            }
        }
        foreach (var (missionId, ring) in run.State.AreaRings.Where(r => !live.Contains(r.Key)).OrderBy(r => r.Key).ToList())
        {
            if (sim.Doodads[ring.Ring] is POIDoodad poi) sim.Doodads.Remove(poi, dispose: true);
            run.State.AreaRings.Remove(missionId);
        }
    }

    static (Cosmoteer.Generators.Simulation.SimulationGenerator Generator, HashSet<ID<Cosmoteer.Generators.Simulation.SimObjectSpawner>> Tags)? _missionTags; // static-state: process-lifetime tag cache keyed by SimulationGenerator

    /// <summary>
    /// Spec 996: the spawn tags of the target area markers that the rules spawn for a mission: a target area doodad spawner whose parent
    /// spawner also holds a mission spawner (the Prototype carrier's area, the Capture area, the escort jump points, the survey markers).
    /// A tag that a target area outside such a group also has is left out, so world rings (the belt passes) never count. Read from the
    /// sector's system generator, once for each generator.
    /// </summary>
    internal static HashSet<ID<Cosmoteer.Generators.Simulation.SimObjectSpawner>> MissionTags(SimRoot sim)
    {
        var generator = ((Cosmoteer.Modes.Career.CareerSimModeManager)sim.Mode).SectorType.SystemGenerator;
        if (_missionTags is { } cached && ReferenceEquals(cached.Generator, generator)) return cached.Tags;
        HashSet<ID<Cosmoteer.Generators.Simulation.SimObjectSpawner>> mission = [], world = [];
        static bool IsArea(Cosmoteer.Generators.Simulation.SimSpawner s) =>
            s is Cosmoteer.Generators.Simulation.DoodadSpawner d && d.DoodadTypes.Any(t => t.Type == TargetArea);
        void Visit(IEnumerable<Cosmoteer.Generators.Simulation.SimSpawner> subs)
        {
            var list = subs.ToList();
            bool hasMission = MissionArea.AllSpawners(list).Any(x => x is MissionSpawner);
            foreach (var area in list.Where(IsArea).Cast<Cosmoteer.Generators.Simulation.DoodadSpawner>())
                (hasMission ? mission : world).UnionWith(area.Tags ?? []);
            foreach (var group in list.OfType<Cosmoteer.Generators.Simulation.SimObjectSpawner>())
                if (group.SubSpawners is { } inner) Visit(inner);
        }
        Visit(generator.Spawners);
        mission.ExceptWith(world);
        _missionTags = (generator, mission);
        Log.Info($"mission marker tags: [{string.Join(" ", mission.Select(t => t.ToString()).Order())}]");
        return mission;
    }

    /// <summary>
    /// Spec 996: a target area marker that the rules spawned for a mission lives only while a mission in progress or an offer names it.
    /// A mission spawner that drops its offer (the objective found no valid place) leaves its area marker behind, hidden until the
    /// players explore it (playtest 2026-11-30: "big target area with no clear of what it is"). Sim tick, once each game second.
    /// </summary>
    static void SweepOrphans(Run run, SimRoot sim)
    {
        var tags = MissionTags(sim);
        if (tags.Count == 0) return;
        HashSet<ObjectID>? owned = null;
        foreach (var poi in sim.Doodads.OfType<POIDoodad>().Where(p => p.Rules.ID == TargetArea && p.Tags is { } t && t.Overlaps(tags)).OrderBy(p => p.UniqueID).ToList())
        {
            owned ??= run.Mode.Missions.SelectMany(LiveOf).Concat(Contracts.ContractBook.Offers(sim).SelectMany(o => Of(o.Mission))).ToHashSet();
            if (owned.Contains(poi.UniqueID)) continue;
            sim.Doodads.Remove(poi, dispose: true);
            Log.Info($"marker {poi.UniqueID} [{string.Join(" ", poi.Tags!.Select(t => t.ToString()).Order())}] removed: no mission in progress or offer names it");
        }
    }

    /// <summary>
    /// Spec 2293: the area of the mission's first active Hot Cargo objective in this system that no discovered marker of the mission
    /// (<see cref="Of"/>: the markers that its objectives own) covers with its circle, or null. Sim state only: Mission.IsPOIAssociated
    /// can read the local player's radar (the hand-over hides its marker while the contact is on radar), so it is not used here.
    /// </summary>
    internal static Circle? AreaToMark(GameRoot game, SimRoot sim, Mission m, ObjectID? ownRing)
    {
        ObjectID here = sim.NodeId();
        var own = Objectives(m).SelectMany(OwnedBy).Where(id => id != ownRing).Select(id => sim.Doodads[id] as POIDoodad)
            .OfType<POIDoodad>().Where(p => !p.IsUndiscovered).ToList();
        foreach (var o in ActiveHotCargo(game, m, here))
        {
            if (o.GetAreaLocation(game) is not { } area) continue;
            if (!own.Any(p => p.WorldLocation.DistanceTo(area.Center) <= p.WorldUniformScale)) return area;
        }
        return null;
    }

    /// <summary>
    /// Spec 1972: the map shows the mission: a discovered or explored target area marker that the mission names, a station that the
    /// mission names (vanilla draws the mission icon on the station's landmark), or a ship that it names on the local player's radar
    /// (vanilla ShipIndicatorSource). Reads the local view: for checks only, never for sim state. Limit: a station counts also when it
    /// hides until found. Revisit if a Hot Cargo mission targets a hidden station.
    /// </summary>
    internal static bool Shown(SimRoot sim, Mission m, IEnumerable<POIDoodad> pois) =>
        pois.Any(p => (!p.IsUndiscovered || p.IsExplored) && m.IsPOIAssociated(p))
        || Cosmoteer.Ships.Special.SpaceStation.GetStations(sim, onlyOperating: false).Any(st => m.IsShipAssociated(st.MetaShip))
        || sim.Ships.Any(s => !s.IsJunk && s.IsWithinRadarOfLocalPlayer && m.IsShipAssociated(s)); // determinism: a check that reads the local view

    /// <summary>The active Hot Cargo objectives of a mission in progress whose place is this system.</summary>
    internal static IEnumerable<Objective> ActiveHotCargo(GameRoot game, Mission m, ObjectID here)
    {
        var active = new List<Objective>();
        m.GetObjectives(active, null, activeOnly: true);
        return active.Where(o => o.Completion == CompletionState.InProgress && o.GetType().Assembly == typeof(MissionMarkers).Assembly
            && o.GetFirstMapNode(game)?.UniqueID == here);
    }

    /// <summary>The vanilla target area marker at the area: spawned, moved, or spawned again when its size changes. Removed when area is null.</summary>
    static ObjectID? Ring(SimRoot sim, ObjectID? id, Circle? area)
    {
        var ring = id is { } existing ? sim.Doodads[existing] as POIDoodad : null;
        if (ring is not null && (area is not { } a || MathF.Abs(ring.WorldUniformScale - a.Radius) > 1f))
        {
            sim.Doodads.Remove(ring, dispose: true);
            ring = null;
        }
        if (area is not { } at) return null;
        if (ring is null)
        {
            var rules = GameApp.Rules.GetDoodadRules(TargetArea) as POIDoodadRules ?? throw new InvalidOperationException($"{TargetArea} is not a POI doodad");
            ObjectID newId;
            do newId = ObjectID.NewRandom(sim.Rand); while (!sim.IsObjectIDAvailable(newId));
            ring = (POIDoodad)rules.SpawnAt(sim, at.Center, Halfling.Geometry.Direction.Zero, sim.Rand, null, null, null, loadInstantly: true, id: newId, scaleFactor: at.Radius);
        }
        ring.Location = at.Center;
        return ring.UniqueID;
    }

    /// <summary>
    /// Spec 2293: the mission names its shared ring, and every marker that an objective in progress owns (IMissionMarkers) when the
    /// objective does not decide that itself (no IsPOIAssociated of its own). So the map draws them with the mission icon and name, and
    /// no objective can forget it (the Mayday ring and the escort's alone ring did).
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(Mission), nameof(Mission.IsPOIAssociated))]
    static class RingAssociated
    {
        static void Postfix(Mission __instance, POIDoodad poi, ref bool __result)
        {
            if (__result || Run.Current is not { } run) return;
            __result = run.State.AreaRings.TryGetValue(__instance.MissionID, out var ring) && ring.Ring == poi.UniqueID
                || Objectives(__instance).Any(o => o.Completion == CompletionState.InProgress && o is IMissionMarkers && !NamesOwnPois(o.GetType())
                    && OwnedBy(o).Contains(poi.UniqueID));
        }
    }

    static readonly Dictionary<Type, bool> OwnPoiRule = []; // static-state: process-lifetime reflection cache keyed by Type

    /// <summary>True when the objective type has its own IsPOIAssociated, so it decides which of its markers the map names.</summary>
    static bool NamesOwnPois(Type type)
    {
        lock (OwnPoiRule)
        {
            if (OwnPoiRule.TryGetValue(type, out bool own)) return own;
            return OwnPoiRule[type] = type.GetMethod(nameof(Objective.IsPOIAssociated), [typeof(POIDoodad)])?.DeclaringType != typeof(Objective);
        }
    }
}
