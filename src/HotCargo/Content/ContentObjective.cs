using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Resources;
using Cosmoteer.GalaxyMap;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Cosmoteer.Ships;
using Halfling;
using Halfling.Geometry;
using Halfling.Gui.Components.Text;
using Halfling.PortableHashing;
using Halfling.Random;
using Halfling.Serialization;
using Halfling.Serialization.Generic;
using HotCargo.Core;
using VanillaMission = Cosmoteer.Modes.Career.Missions.Mission;
using HotCargo.Ui;
using HotCargo.Content.Escorts;

namespace HotCargo.Content;

/// <summary>
/// Spec 2630, 2633: the one objective of a content mission. It derives from vanilla Sequential: its children are the objective tree of
/// the steps (spec 2633), where vanilla has the step a vanilla objective, and a run of content steps a <see cref="ContentSteps"/>. This
/// objective holds all state of the mission (the roll seed and counts, the spawns, the started steps, the pay) and runs the content
/// steps. It saves the content ID and the state, never the definition (spec 2672).
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoContent")]
internal sealed class ContentObjective : SequentialObjective, Missions.IMissionMarkers, Events.IMissionCargo, Missions.IWaveFocus, Missions.ITargetLoss
{
    [ReflectiveSerialization(Explicit = true)]
    [SerialDerivedType(TypeName = "HotCargoContent")]
    [TrackMultipleReferences]
    [ReflectivePortableHashing(Explicit = true)]
    public sealed class Spawner : SequentialObjective.Spawner
    {
        /// <summary>The full content ID of the mission.</summary>
        [Serialize, PortableHash] public string Content = "";

        /// <summary>The offering station of a board offer: the nearest station of the board's kind to the place, the one that the mission spawner names (SpawnAtTag).</summary>
        static SimSpawner.SpawnedObject? OfferStation(ContentRuntime.MissionPlan plan, SpawnedObjectCollection objects, Vector2 loc) =>
            plan.Definition.Offer is BoardOffer board && objects.TryGetValue(new ID<SimObjectSpawner>(ContentLoader.Snake(board.At.ToString()) + "_station"), out var stations)
                ? stations.MinBy(s => s.Location.Center.DistanceTo(loc)) : null;

        public override Objective? CreateObjectiveImpl(SimRoot sim, VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, out bool invalid)
        {
            var plan = ContentRuntime.Plan(Content);
            // The mission gets its faction after its objectives, so the station's faction comes from the spawned objects: the nearest
            // station of the board's kind, the one that the mission spawner names (SpawnAtTag).
            if (plan.Definition is { Faction: StationFaction { Required: true } } && OfferStation(plan, objects, loc)?.Faction is null)
            {
                Log.Info($"content offer {Content} dropped: the station has no faction");
                invalid = true;
                return null;
            }
            var game = sim.RequireGame();
            double now = Run.Current is { } run && run.Game == game ? run.State.GameSeconds : 0;
            ulong seed = rand.UInt64();
            var children = CreateSubObjectives(sim, mission, rand, objects, loc, out invalid);
            if (invalid) return null;
            var objective = new ContentObjective(Content, plan.Hash, sim.NodeId(), children) { Seed = seed, OfferedAt = now };
            var parents = plan.OfferSpawns.SelectMany(p => p.Required.Children.Select(c => (Child: c, Parent: p))).ToDictionary(x => x.Child, x => x.Parent);
            foreach (var spawn in plan.OfferSpawns)
            {
                // A group places its children and leaves no object of its own.
                if (spawn.Required is GroupSpawn) continue;
                var state = new SpawnState { Spawn = spawn.Name };
                if (spawn.Required is ExistingSpawn existing)
                {
                    // Spec 2633: the nearest object of the world with the tag, to the parent's place or the offering station.
                    var near = parents.TryGetValue(spawn, out var parent) && objective.Spawns.FirstOrDefault(s => s.Spawn == parent.Name) is { } p ? p.Location : loc;
                    var tag = new ID<SimObjectSpawner>(existing.Tag.Value);
                    // Spec 2624: the nearest object that keeps the AwayFrom gaps; when none keeps them, the one that comes closest. The first
                    // in the collection's order on a tie, so every machine picks the same one.
                    float Short(SimSpawner.SpawnedObject o) => existing.AwayFrom.Select(a => Math.Max(0f, ContentSpawnText.Value(a.Distance) - Gap(a.Of, o.Location.Center))).DefaultIfEmpty(0f).Max();
                    float Gap(TagOrSpawn of, Vector2 at) => of.Spawn is { } s
                        ? (objective.Spawns.FirstOrDefault(x => x.Spawn == s.Name) ?? throw new InvalidOperationException($"{spawn.Name}: keeps away from {s.Name}, which is not placed before it")).Location.DistanceTo(at)
                        : objects.TryGetValue(new ID<SimObjectSpawner>(of.Tag!.Value.Value), out var tagged) && tagged.Count > 0 ? tagged.Min(t => t.Location.Center.DistanceTo(at)) : float.MaxValue;
                    var found = objects.TryGetValue(tag, out var candidates) ? candidates.Where(o => o.UniqueID is not null).MinBy(o => (Short(o), o.Location.Center.DistanceTo(near))) : null;
                    if (found?.UniqueID is not { } id)
                    {
                        invalid = true;
                        return null;
                    }
                    state.Location = found.Location.Center;
                    // A doodad (live or in stasis) is a place of the world; anything else is a ship (a station in stasis has its own spawner type).
                    if (sim.Doodads[id] is not null || sim.Stasis.Any(x => x is Cosmoteer.Simulation.Stasis.StasisDoodadSpawner && x.ReservedObjectID == id)) state.World.Add(id);
                    else state.AddShips(game, sim.NodeId(), [id]);
                    objective.Spawns.Add(state);
                    continue;
                }
                if (spawn.Required is FieldSpawn field)
                {
                    var near = parents.TryGetValue(spawn, out var parent) && objective.Spawns.FirstOrDefault(s => s.Spawn == parent.Name) is { } p ? p.Location : loc;
                    if (ContentMining.PickField(sim, objects, field, near) is not { } picked)
                    {
                        invalid = true;
                        return null;
                    }
                    (state.Location, state.Radius, state.Ore) = (picked.Area.Center, picked.Area.Radius, picked.Ore.ToString());
                    objective.Spawns.Add(state);
                    continue;
                }
                // A miner spawns last, when nothing can drop the offer any more (see below).
                if (spawn.Required is MinerSpawn) continue;
                // This offer group spawned the objects with the spawn's tag (spec 2617). Objects of older offers with the same tag are in
                // the collection too, as existing objects without a batch, so only this batch counts. A spawn with a chance, or below
                // one, can be missing.
                var list = objects.TryGetValue(new ID<SimObjectSpawner>(ContentRuntime.SpawnTag(spawn)), out var tagged) ? tagged.Where(o => o.BatchNum is not null).ToList() : [];
                if (list.Count < spawn.Required.AtLeast)
                {
                    if (plan.OptionalSpawns.Contains(spawn)) continue;
                    invalid = true;
                    return null;
                }
                state.Location = list[^1].Location.Center;
                if (spawn.Required is ShipsSpawn or BaseSpawn)
                    state.AddShips(game, sim.NodeId(), list.Select(o => o.UniqueID ?? throw new InvalidOperationException($"{spawn.Name}: a ship without an ID")));
                else
                    foreach (var o in list)
                    {
                        state.Markers.Add(o.UniqueID ?? throw new InvalidOperationException($"{spawn.Name}: an object without an ID"));
                        state.Points.Add(o.Location.Center);
                    }
                objective.Spawns.Add(state);
            }
            // Spec 2633: markers that move onto a route from a ship of the offer. No route drops the offer.
            foreach (var spawn in plan.OfferSpawns)
            {
                if (spawn.Required is not MarkerSpawn { OnRoute: { } route } || objective.Spawns.FirstOrDefault(s => s.Spawn == spawn.Name) is not { } marker) continue;
                var start = (objective.Spawns.FirstOrDefault(s => s.Spawn == route.From.Name) ?? throw new InvalidOperationException($"{spawn.Name}: the route starts at {route.From.Name}, which has no state")).Location;
                Vector2? destination = route switch
                {
                    WatchedRoute when LeadRoute.Pick(sim, objects, start, marker.Location, ContentSpawnText.RouteSunClearance) is { } picked => Watched(marker, picked),
                    WatchedRoute => null,
                    _ => ConvoyRoutes.Route(sim, objects, start, marker.Location, ContentSpawnText.RouteSunClearance),
                };
                if (destination is not { } to)
                {
                    invalid = true;
                    return null;
                }
                // POI doodads never go into stasis (POIDoodadRules.CanSpawnIntoStasis), so the spawned marker is live.
                foreach (var id in marker.Markers) (sim.Doodads[id] ?? throw new InvalidOperationException($"{spawn.Name}: the marker {id} is not live")).Location = to;
                marker.Location = to;
                marker.Points = [to];
            }
            // Spec 1868: a miner is a ship that C# spawns now, so it comes after every check that can drop the offer: a dropped offer
            // leaves no ship behind.
            foreach (var spawn in plan.OfferSpawns)
            {
                if (spawn.Required is not MinerSpawn miner) continue;
                var field = objective.Spawns.FirstOrDefault(s => s.Spawn == miner.Field.Name)
                    ?? throw new InvalidOperationException($"{spawn.Name}: the field spawn {miner.Field.Name} is not a spawn of the mission");
                var station = OfferStation(plan, objects, loc) ?? throw new InvalidOperationException($"{spawn.Name}: a miner needs a board offer at a station");
                var ship = ContentMining.SpawnMiner(sim, rand, miner, station, field);
                var minerState = new SpawnState { Spawn = spawn.Name, Location = ship.DetWorldCenter };
                minerState.AddShips(game, sim.NodeId(), [ship.UniqueID]);
                objective.Spawns.Add(minerState);
            }
            // Spec 2633: a vanilla defeat shows the area that the offer resolved, so it is the same place as a step that reads that spawn.
            foreach (var (node, defeat) in objective.VanillaDefeats(plan))
                if (node.Defeat.Area is { } area)
                {
                    var place = objective.SpawnOf(area);
                    defeat.POIDoodadID = place.World.Concat(place.Markers).LastOrDefault() is { } id && id != default
                        ? id : throw new InvalidOperationException($"{area.Name}: the defeat area has no object");
                }
            // The tier of the mission: the highest tier of its places (spec 139) plus the mission's offset, at least 1.
            var tiers = ((CareerSimModeManager)sim.Mode).TierFields;
            objective.Tier = Math.Max(1, objective.Spawns.SelectMany(s => s.Places).Select(tiers.GetTier).DefaultIfEmpty(tiers.GetTier(loc)).Max() + plan.Definition.TierOffset);
            var t = ContentRuntime.TunablesFor(game);
            for (int i = 0; i < plan.Pays.Count; i++)
                foreach (var pay in plan.Pays[i].Effect.Pay)
                    if (ContentRuntime.CreateReward(pay, mission, rand, objects, loc, objective.Tier, t, mission.Faction) is { } reward)
                    {
                        objective.AddReward(reward);
                        objective.RewardEffects.Add(i);
                    }
            return LastCreated = objective;
        }
    }

    /// <summary>
    /// The objective that the spawner made last, in sim logic. Only ContentRuntime.SpawnOffer reads it. Limit: the vanilla MissionSpawner
    /// creates the objective inside DoSpawn, which returns nothing, and adds the mission to the log a step later
    /// (SimRoot.EnqueueDeterministic), so no return path exists. Revisit if Hot Cargo replaces the vanilla mission spawner.
    /// </summary>
    internal static ContentObjective? LastCreated; // static-state: transient spawner return channel, cleared on GameStarted

    /// <summary>Spec 1890: a watched route also keeps its main danger, for the route hint token.</summary>
    static Vector2 Watched(SpawnState marker, (Vector2 Destination, RouteDanger Danger) picked)
    {
        marker.Danger = picked.Danger;
        return picked.Destination;
    }

    /// <summary>A spawn of this mission instance: where it is, its marker, and its ships (spec 2617).</summary>
    [ReflectiveSerialization(Explicit = true)]
    internal sealed class SpawnState
    {
        [Serialize] public string Spawn = "";
        /// <summary>The place of the spawn: its latest object.</summary>
        [Serialize] public Vector2 Location;
        /// <summary>The doodads of a marker spawn, in spawn order. They belong to the mission (spec 2671).</summary>
        [Serialize(Optional = true)] public List<ObjectID> Markers = [];
        /// <summary>The places of the objects of a marker spawn, in spawn order.</summary>
        [Serialize(Optional = true)] public List<Vector2> Points = [];
        /// <summary>Doodads of the world that an existing spawn found. The mission never removes them.</summary>
        [Serialize(Optional = true)] public List<ObjectID> World = [];
        [Serialize(Optional = true)]
        [NotInRunHash("ContentObjective.GetIntegrityHash hashes each ship by the vanilla rule (its node and ID): ObjectiveTargetShip also saves name and tier caches that the UI fills on one machine")]
        public List<ObjectiveTargetShip> Ships = [];
        /// <summary>
        /// The hull IDs of <see cref="Ships"/>, in the same order. Vanilla clears the ID of an ObjectiveTargetShip when its ship becomes a
        /// wreck (OnTargetShipChanged), so a step that follows the hull (a wreck that the players claim) reads it here.
        /// </summary>
        [Serialize(Optional = true)] public List<ObjectID> Hulls = [];

        internal void AddShips(GameRoot game, ObjectID node, IEnumerable<ObjectID> ids)
        {
            foreach (var id in ids)
            {
                Ships.Add(new ObjectiveTargetShip(game, node, id));
                Hulls.Add(id);
            }
        }
        /// <summary>Spec 1890: the main danger of a watched route, for the route hint token; null for any other spawn.</summary>
        [Serialize(Optional = true)] public RouteDanger? Danger;
        /// <summary>Spec 2446: how many tiers the largest hull of a wave is above the wave's tier (a near-tier pick can go above).</summary>
        [Serialize(Optional = true)] public int HullsAboveTier;
        /// <summary>Spec 1860: the radius of a field spawn's field; 0 for any other spawn.</summary>
        [Serialize(Optional = true)] public float Radius;
        /// <summary>Spec 1860: the ore of a field spawn (a resource ID); null for any other spawn.</summary>
        [Serialize(Optional = true)] public string? Ore;
        /// <summary>Spec 2637: Boost order clicks since the last spawn of this wave, and the ships and tiers that they add to the next one.</summary>
        [Serialize(Optional = true)] public int Boosts;
        [Serialize(Optional = true)] public float BoostShips;
        [Serialize(Optional = true)] public float BoostTiers;

        /// <summary>Each object of the spawn as a place: the points of a marker spawn, else its one place.</summary>
        internal IReadOnlyList<Vector2> Places => Points.Count > 0 ? Points : [Location];

        /// <summary>A ship place moves with its first loaded ship; a ship in stasis keeps its last place.</summary>
        internal void Follow()
        {
            if (Ships.FirstOrDefault(a => a.TargetShip is not null)?.TargetShip is { } ship) Location = ship.DetWorldCenter;
        }
    }

    /// <summary>How often a roll fired. Each firing draws from its own stream (spec 2635).</summary>
    [ReflectiveSerialization(Explicit = true)]
    internal sealed class RollCount
    {
        [Serialize] public string Roll = "";
        [Serialize] public int Count;
    }

    [Serialize] public string Content { get; private set; } = "";
    [Serialize] public string DefinitionHash { get; private set; } = "";
    [Serialize] public ObjectID NodeId { get; private set; }
    [Serialize] ulong Seed { get; init; }
    /// <summary>The tier of the mission: the highest tier of its offer places.</summary>
    [Serialize(Optional = true)] internal int Tier { get; private set; } = 1;
    /// <summary>Run game seconds at the offer: the start of a growing chance (spec 2635).</summary>
    [Serialize] double OfferedAt { get; set; }
    /// <summary>Full IDs of the steps that an outcome started (Outcomes.Then).</summary>
    [Serialize(Optional = true)] List<string> Started { get; set; } = [];
    [Serialize(Optional = true)] internal List<SpawnState> Spawns { get; private set; } = [];
    /// <summary>The allegiance of the mission's raiders (<see cref="Raiders"/>); 0 until the first use.</summary>
    [Serialize(Optional = true)] internal int RaidAllegiance { get; private set; }
    [Serialize(Optional = true)] List<RollCount> Rolls { get; set; } = [];
    /// <summary>For each reward of this objective, in order, the index of the pay effect that adds it (<see cref="ContentRuntime.MissionPlan.Pays"/>).</summary>
    [Serialize(Optional = true)] public List<int> RewardEffects { get; private set; } = [];
    /// <summary>The pay effects that fired.</summary>
    [Serialize(Optional = true)] public List<int> PayFired { get; private set; } = [];
    /// <summary>The pay effects that paid: a track pays its fired pay effects when it ends (spec 2627).</summary>
    [Serialize(Optional = true)] List<int> PayGiven { get; set; } = [];
    /// <summary>Spec 1107: the steps whose <see cref="StepDef.Seed"/> item is in its ship.</summary>
    [Serialize(Optional = true)] List<string> Seeded { get; set; } = [];

    public override string ScriptTypeName => "HotCargoContent";

    IEnumerable<ObjectID> Missions.IMissionMarkers.MarkerIds => Spawns.SelectMany(s => s.Markers);

    /// <summary>Objects of the world that the offer found (a belt pass ring that a vanilla defeat shows); the marker sweep never removes them.</summary>
    IEnumerable<ObjectID> Missions.IMissionMarkers.WorldIds => Spawns.SelectMany(s => s.World);

    /// <summary>Spec 1101, 1144: the items that the running steps hold for the mission, for the take-back when it leaves the log.</summary>
    public IReadOnlyList<ID<ResourceRules>> CargoToTakeBack =>
        Completion == CompletionState.InProgress && Mission is { } m
            ? [.. Running.SelectMany(t => t.Run is { } r ? r.Cargo(Context(t, m.Game)) : []).Select(i => new ID<ResourceRules>(i.Value))]
            : [];

    /// <summary>Spec 1330: the items of the mission's steps that scavengers and thieves leave alone, from the start.</summary>
    public IEnumerable<ID<ResourceRules>> Items =>
        Plan is { } p ? p.Tree.Flatten().Select(x => x.Step.Required.KeptItem).OfType<ResourceId>().Select(i => new ID<ResourceRules>(i.Value)) : [];

    /// <summary>Spec 1101: the items that the accept gives.</summary>
    public IEnumerable<ID<ResourceRules>> GivenOnAccept =>
        Plan is { } p ? p.Tree.Flatten().Select(x => x.Step.Required.GivenOnAccept).OfType<ResourceId>().Select(i => new ID<ResourceRules>(i.Value)) : [];

    ContentObjective(string content, string hash, ObjectID nodeId, IEnumerable<Objective> children) : base(children)
    {
        Content = content;
        DefinitionHash = hash;
        NodeId = nodeId;
        Link();
    }

    [GenericConstructor]
    ContentObjective(GenericSerialReader reader) : base(reader) => Link();

    /// <summary>The runs of content steps in the tree, in track order. Each knows this objective, which runs its steps.</summary>
    IReadOnlyList<ContentSteps> _tracks = [];

    void Link()
    {
        var all = new List<ContentSteps>();
        foreach (var child in SubObjectives) child.GetObjectives(all);
        foreach (var track in all) track.Owner = this;
        _tracks = [.. all.OrderBy(t => t.Track)];
    }

    /// <summary>True for a step that an outcome starts (Outcomes.Then): it waits for that outcome, and the track passes it without one.</summary>
    bool IsThen(Step step) => Plan?.Tree.ThenSteps.Contains(step) == true;

    /// <summary>The plan, or null when the content is gone or changed since this mission started (spec 2672).</summary>
    internal ContentRuntime.MissionPlan? Plan => ContentRuntime.TryPlan(Content) is { } p && p.Hash == DefinitionHash ? p : null;

    /// <summary>The steps of a track; empty when the content is gone or changed.</summary>
    internal IReadOnlyList<Step> StepsOf(ContentSteps track) => Plan is { } p ? p.Tree.Tracks[track.Track] : [];

    internal StepDef? CurrentStep(ContentSteps track) => track.StepIndex < StepsOf(track).Count ? StepsOf(track)[track.StepIndex].Definition : null;

    /// <summary>The tracks that run now: vanilla registered them (their turn in the tree came), and they have not ended.</summary>
    /// <summary>True when the mission ended, or an End effect ended every track: no later effect runs.</summary>
    bool Ended => Completion != CompletionState.InProgress || _tracks.All(t => t.Completion != CompletionState.InProgress);

    internal IEnumerable<ContentSteps> Running => _tracks.Where(t => t.Mission is not null && t.Completion == CompletionState.InProgress);

    /// <summary>Tests: the first running track, else the last track that ran.</summary>
    internal ContentSteps CurrentTrack => Running.FirstOrDefault() ?? _tracks.LastOrDefault(t => t.StepIndex > 0) ?? _tracks.FirstOrDefault()
        ?? throw new InvalidOperationException($"{Content}: the mission has no content steps");

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        // Spec 2672: every saved value of this objective (base Sequential hashes the children), so a new field can never be missing here.
        ContentIntegrity.Add(iHash, this);
        foreach (var spawn in Spawns)
            foreach (var ship in spawn.Ships) ship.GetIntegrityHash(iHash);
    }

    public override int GetTypeIntegrityHash() => 0x4843_434E; // "HCCN"

    /// <summary>Spec 1972, 2293: the area of the running step for the mission's shared map ring, from its runtime.</summary>
    internal Circle? AreaOf(ContentSteps track, GameRoot game) =>
        track.Completion == CompletionState.InProgress && game.Sim?.MapNode?.UniqueID == NodeId && track.Run is { } run ? run.Area(Context(track, game)) : null;

    /// <summary>The context of a track's running step.</summary>
    internal StepContext Context(ContentSteps track, GameRoot game) =>
        new(this, track, StepsOf(track)[Math.Min(track.StepIndex, StepsOf(track).Count - 1)], game);

    public override Range<int>? GetTierRange(SimRoot curSim) =>
        base.GetTierRange(curSim) is { } r ? new Range<int>(Math.Min(r.Min, Tier), Math.Max(r.Max, Tier)) : new Range<int>(Tier, Tier);

    /// <summary>
    /// The ships that the running step names: the targets of a defeat, the ship of a meet or a delivery, and the step's own ship (the piece
    /// that holds a recover part after a split). Telemetry, the map, and the debris decay (spec 1241).
    /// </summary>
    internal bool IsShipAssociated(ContentSteps track, MetaShip ship) =>
        track.Completion == CompletionState.InProgress && (CurrentStep(track)?.ShipSpawn is { } spawn && Spawn(spawn) is { } named
            && named.Ships.Any(a => a.TargetMetaShip == ship)
            || track.Run is { } run && Mission?.Game is { } game && run.StepShip(Context(track, game))?.ShipID == ship.UniqueID);

    public override bool IsPOIAssociated(POIDoodad poi) =>
        base.IsPOIAssociated(poi) || Completion == CompletionState.InProgress && Spawns.Any(s => s.Markers.Contains(poi.UniqueID) || s.World.Contains(poi.UniqueID));

    public override void GetStringArgs(Dictionary<string, object?> args, GameRoot game)
    {
        base.GetStringArgs(args, game);
        if (ContentRuntime.TryPlan(Content) is not { } plan) return;
        args["content_name"] = plan.Definition.Title;
        args["content_desc"] = plan.Definition.Text.Render(t => Fill(t, game));
    }

    /// <summary>
    /// Spec 2627: a pay shows when it fired, or when it can still fire: its step has not ended, the step is not hidden or an outcome
    /// started it, and the roll on its way has not fired. So a trap's survival pay stays hidden until the trap springs.
    /// </summary>
    public override void GetRewardDisplayLines(List<(ITextProvider Text, ITextProvider? Tooltip)> lines, GameRoot game, Dictionary<int, int>? implicitFame = null)
    {
        // The rewards of the vanilla children (base Sequential would also show all of this objective's rewards).
        foreach (var child in SubObjectives) child.GetRewardDisplayLines(lines, game, implicitFame);
        if (Plan is not { } plan) return;
        var rewards = Rewards ?? [];
        for (int i = 0; i < rewards.Count; i++)
        {
            int effect = RewardEffects.ElementAtOrDefault(i);
            var pay = plan.Pays[effect];
            var track = _tracks.Single(t => StepsOf(t).Contains(pay.Step));
            bool canFire = StepsOf(track).ToList().IndexOf(pay.Step) >= track.StepIndex && (!IsThen(pay.Step) || Started.Contains(pay.Step.Name))
                           && (pay.FirstRoll is null || !Rolls.Any(r => r.Roll == pay.FirstRoll.Name && r.Count > 0));
            if (!PayFired.Contains(effect) && !canFire) continue;
            rewards[i].GetDisplayLines(lines, game, implicitFame);
            if (rewards[i] is FameReward fame) implicitFame?.Remove(fame.MaxFame);
        }
    }

    /// <summary>The lines of a track: its running step, or the last step that ran. A hidden step that no outcome started never shows.</summary>
    internal void LinesOf(ContentSteps track, List<DisplayLine> lines, GameRoot game)
    {
        var steps = StepsOf(track);
        if (steps.Count == 0) return;
        if (track.Completion == CompletionState.InProgress && track.StepIndex < steps.Count && track.Run is { } run)
        {
            var c = Context(track, game);
            run.Lines(c, lines);
            // Spec 2637: the enabled orders, under the step's lines. The state is sim state, so every machine shows the same lines.
            for (int i = 0; i < c.Def.Orders.Count; i++)
                if (run.Enabled(c, c.Def.Orders[i].Order)) AddOrder(c, lines, c.Def.Orders[i].Text, i);
            return;
        }
        int index = Math.Min(track.StepIndex, steps.Count - 1);
        while (index >= 0 && IsThen(steps[index]) && !Started.Contains(steps[index].Name)) index--;
        if (index < 0) return;
        var shown = new StepContext(this, track, steps[index], game);
        // A step kind with a line of its own (a hand-over with an item) shows the line of a fresh runtime: the offer, and the step after it ended.
        if (steps[index].Definition is { LineText: null } def && def.NewRun() is { } fresh)
        {
            var own = new List<DisplayLine>();
            fresh.Lines(shown, own);
            lines.AddRange(own.Select(l => l with { State = track.Completion }));
            return;
        }
        AddLine(shown, lines, steps[index].Definition?.LineText, track.Completion);
    }

    /// <summary>Adds a live line of a text, if any: a growing chance or a count changes while the offer or the log shows it.</summary>
    internal void AddLine(StepContext c, List<DisplayLine> lines, Text? text, CompletionState state)
    {
        if (text is null) return;
        var game = c.Game;
        lines.Add(new DisplayLine { Text = new LiveText(() => text.Render(t => Fill(t, game))), State = state });
    }

    /// <summary>
    /// Spec 2637: a clickable order line. A click is UI: it sends one ContentOrderInput with the track, its step index and the order, and
    /// the input runs the order on every machine.
    /// </summary>
    void AddOrder(StepContext c, List<DisplayLine> lines, Text text, int order)
    {
        var game = c.Game;
        var track = c.Track;
        lines.Add(new DisplayLine
        {
            Text = new LiveText(() => text.Render(t => Fill(t, game))),
            State = CompletionState.InProgress,
            CanFocus = _ => true,
            OnFocused = g => { if (Mission is { } m) ContentOrderInput.Send(g, m, track, order); },
        });
    }

    /// <summary>Spec 2637: runs an order from ContentOrderInput. Only while the mission, the track and the same step run.</summary>
    internal void RunOrder(SimRoot sim, int trackId, int stepIndex, int order, int playerIndex)
    {
        var track = Running.FirstOrDefault(t => t.Track == trackId);
        if (Completion != CompletionState.InProgress || track?.Run is not { } run || track.StepIndex != stepIndex || !sim.NodeId().Equals(NodeId))
        {
            Log.Info($"content mission {Content}: order {order} of track {trackId} step {stepIndex} from player {playerIndex} does not apply now");
            return;
        }
        var c = Context(track, sim.RequireGame());
        if (order < 0 || order >= c.Def.Orders.Count) throw new InvalidOperationException($"{Content}: the step {c.Step.Name} has no order {order}");
        run.RunOrder(c, order, playerIndex);
    }

    /// <summary>The hull share of a ship in whole percent: the health of its parts, weighted by their cost (spec 2433).</summary>
    internal static int HullPercent(Ship ship) => (int)Math.Round(100f * Hunters.HunterOrders.HealthFraction(ship));

    /// <summary>Spec 2618: the value of a token for this mission now. The content check holds the token's place and subject kind.</summary>
    string Fill(Token token, GameRoot game) => token.Key switch
    {
        TokenKey.MissionSystem => game.Map.Nodes[NodeId]?.Name ?? throw new InvalidOperationException($"{Content}: the map has no node {NodeId}"),
        TokenKey.Crates => (Run.Current ?? throw new InvalidOperationException($"{Content}: the crates token needs a run")).State.FleetTech.ToString(CultureInfo.InvariantCulture),
        TokenKey.Chance => ContentRuntimeModel.Percent(ChanceNow(Subject<Roll>(token), game)).ToString(CultureInfo.InvariantCulture) + "%",
        TokenKey.Defeated => Defeated(SpawnOf(Subject<Spawn>(token))),
        TokenKey.Ship => SpawnOf(Subject<Spawn>(token)).Ships is [var first, ..] ? first.GetXmlTargetName(game.Sim)
            : throw new InvalidOperationException($"{Content}: the ship token reads {token.Subject!.Name}, which has no ships"),
        TokenKey.RouteHint => LeadRoute.Hint(SpawnOf(Subject<Spawn>(token)).Danger
            ?? throw new InvalidOperationException($"{Content}: route_hint reads {token.Subject!.Name}, which has no watched route")),
        TokenKey.Count => Count(SpawnOf(Subject<Spawn>(token))).ToString(CultureInfo.InvariantCulture),
        // An outcome spawn has no ships before it spawns: none alive.
        TokenKey.Alive => (Spawn(Subject<Spawn>(token))?.Ships.Count(a => a.IsAlive) ?? 0).ToString(CultureInfo.InvariantCulture),
        // Only a live hull has parts to read: in stasis or away the line shows "?".
        TokenKey.Hull => Spawn(Subject<Spawn>(token))?.Ships.FirstOrDefault()?.TargetShip is { } hull ? HullPercent(hull).ToString(CultureInfo.InvariantCulture) : "?",
        TokenKey.Ore => ContentMining.OreText(ContentMining.FieldOf(SpawnOf(Subject<Spawn>(token))).Ore),
        TokenKey.TimeLimitMinutes => ((int)(Subject<Step>(token).Required.TimeLimitSeconds
            ?? throw new InvalidOperationException($"{Content}: the step {token.Subject!.Name} has no time limit")) / 60).ToString(CultureInfo.InvariantCulture),
        // The depth needs the players' sim: in another system the line shows "?", not a made-up number.
        TokenKey.HeatDepth => game.Sim?.MapNode?.UniqueID != NodeId ? "?"
            : StepRun.Whole(100f * (ContentEffects.HeatDepth ?? throw new InvalidOperationException("the Worlds area set no HeatDepth"))(game.Sim, SpawnOf(Subject<Spawn>(token)).Location)),
        TokenKey.Waves => Waves(Subject<Step>(token).Required, ContentRuntime.TunablesFor(game)).ToString(CultureInfo.InvariantCulture),
        _ when token.Subject is Step step => StepToken(step, token, game),
        _ => throw new InvalidOperationException($"{Content}: the token {token.Key} has no value in a mission"),
    };

    /// <summary>Spec 137, 140: one wave for each AtShare row, and for each Every row of a Stay the intervals of its held time.</summary>
    static int Waves(StepDef d, Tunables t) => d.Rows.Sum(row => row switch
    {
        AtShareRow => 1,
        EveryRow every => HotCargo.Missions.Mechanics.MechanicsModel.Intervals(((StayStep)d).Seconds(t), every.Seconds(t)),
        _ => 0,
    });

    static string Defeated(SpawnState s) => string.Create(CultureInfo.InvariantCulture, $"{s.Ships.Count(a => !a.IsAlive)}/{s.Ships.Count}");

    static int Count(SpawnState s) => s.Ships.Count > 0 ? s.Ships.Count : s.Places.Count;

    /// <summary>The subject of a token, of the kind that the content check made sure of.</summary>
    T Subject<T>(Token token) where T : Handle =>
        token.Subject as T ?? throw new InvalidOperationException($"{Content}: the token {token.Key} needs a {typeof(T).Name} subject, not {token.Subject?.GetType().Name ?? "none"}");

    internal float ChanceNow(Roll roll, GameRoot game)
    {
        var t = ContentRuntime.TunablesFor(game);
        double now = Run.Current is { } run && run.Game == game ? run.State.GameSeconds : OfferedAt;
        return roll.Required.Chance switch
        {
            FixedChance f => Math.Clamp(f.Value(t), 0f, 1f),
            GrowingChance g => ContentRuntimeModel.Growing(now - OfferedAt, g.Start(t), g.PerMinute(t), g.Max(t)),
            HeatChance h => Math.Clamp(h.Start(t) + h.PerHeat(t) * (Run.Current is { } r && r.Game == game ? r.State.Heat : 0f), 0f, 1f),
            var c => throw new InvalidOperationException($"unknown chance {c.GetType().Name}"),
        };
    }

    /// <summary>Spec 38: the risk chance of a mission now, from its risk roll. Null: no risk roll, or no content mission.</summary>
    internal static float? RiskOf(VanillaMission m) => Of(m) is { Plan.Definition.Risk: { } risk } content ? content.ChanceNow(risk, m.Game) : null;

    /// <summary>The content objective of a mission, or null when it is no content mission.</summary>
    internal static ContentObjective? Of(VanillaMission m)
    {
        var all = new List<ContentObjective>();
        m.GetObjectives(all);
        return all.FirstOrDefault();
    }

    internal SpawnState? Spawn(Spawn spawn) => Spawns.FirstOrDefault(s => s.Spawn == spawn.Name);

    /// <summary>
    /// The first ship of the spawn is gone. With hull, only a hull that is no longer in the mission's system, live or in stasis, is gone
    /// (it is checked only while that system is the open one). False when the spawn has no ship yet.
    /// </summary>
    internal bool ShipGone(GameRoot game, Spawn spawn, bool hull)
    {
        if (Spawn(spawn)?.Ships.FirstOrDefault() is not { } ship) return false;
        if (!hull) return !ship.IsAlive;
        return HullOf(spawn) is { } id && game.Sim is { } sim && sim.NodeId().Equals(NodeId) && sim.Ships[id] is null && sim.Stasis[id] is null;
    }

    /// <summary>The hull ID of the first ship of the spawn, also after it became a wreck; null when the spawn has no ship yet.</summary>
    internal ObjectID? HullOf(Spawn spawn) => Spawn(spawn)?.Hulls is [var first, ..] ? first : null;

    /// <summary>Spec 2633: an offer goes away when a ship that one of its steps needs is gone.</summary>
    /// <remarks>Only steps that have not ended count: a delivered ship that the contact took is gone, and the pay still waits.</remarks>
    public override bool CheckExpired(GameRoot game)
    {
        string? why = base.CheckExpired(game) ? "vanilla"
            : Plan is { } plan && Ahead(plan).Select(s => (s.Name, Gone: s.Required.Gone(this, game))).FirstOrDefault(x => x.Gone is not null) is { Gone: { } gone } step
                ? $"{step.Name}: {gone}" : null;
        if (why is null) return false;
        // A mission that expires leaves the log with no fail line, so the log says why, once.
        if (!_expiryLogged) Log.Info($"content mission {Content}: expires ({why})");
        _expiryLogged = true;
        return true;
    }

    /// <summary>Not saved: only the log line of <see cref="CheckExpired"/>, once in each session.</summary>
    bool _expiryLogged;

    /// <summary>The steps that have not ended: the running and later steps of each running track, and vanilla steps still in progress.</summary>
    internal IEnumerable<Step> StepsAhead(ContentRuntime.MissionPlan plan) => Ahead(plan);

    IEnumerable<Step> Ahead(ContentRuntime.MissionPlan plan) =>
        _tracks.Where(t => t.Completion == CompletionState.InProgress).SelectMany(t => StepsOf(t).Skip(t.StepIndex))
            .Concat(VanillaLeaves(plan).Where(x => x.Objective.Completion == CompletionState.InProgress).Select(x => x.Step));

    /// <summary>The running step runtimes of every running content mission, each with its context (sim hooks such as a salvaged part).</summary>
    internal static IEnumerable<(StepRun Run, StepContext Context)> RunningSteps(CareerGameModeManager mode, GameRoot game)
    {
        var found = new List<Objective>();
        foreach (VanillaMission m in mode.Missions)
            if (m.Completion == CompletionState.InProgress) m.GetObjectives(found);
        return found.OfType<ContentObjective>().Where(o => o.Completion == CompletionState.InProgress)
            .SelectMany(o => o.Running.Where(t => t.Run is not null).Select(t => (t.Run!, o.Context(t, game))));
    }

    /// <summary>The runtime of the running step with this definition, or null when no track runs it now.</summary>
    internal StepRun? RunOf(StepDef def) =>
        Running.FirstOrDefault(t => t.Run is not null && CurrentStep(t) == def)?.Run;

    /// <summary>Spec 2633: the marker whose route starts at a ship of this spawn (a convoy or watched route), or null.</summary>
    internal SpawnState? RouteFrom(Spawn ship) =>
        Plan?.OfferSpawns.FirstOrDefault(s => s.Required is MarkerSpawn { OnRoute: { } route } && route.From == ship) is { } marker ? Spawn(marker) : null;

    /// <summary>The state of a spawn that a step or a token reads; a loud error when the mission has none (the checks make sure it has).</summary>
    internal SpawnState SpawnOf(Spawn spawn) => Spawn(spawn) ?? throw new InvalidOperationException($"{Content}: the spawn {spawn.Name} has no state");

    /// <summary>The state of the spawn; a new one, with no objects and no place yet, when the spawn did not spawn yet (a Boost order before the first wave).</summary>
    internal SpawnState StateOf(Spawn spawn)
    {
        if (Spawn(spawn) is { } state) return state;
        state = new SpawnState { Spawn = spawn.Name };
        Spawns.Add(state);
        return state;
    }

    /// <summary>A step token: from the run of the step when it runs, else from a fresh run (its start values).</summary>
    string StepToken(Step step, Token token, GameRoot game)
    {
        var track = _tracks.FirstOrDefault(t => StepsOf(t).Contains(step)) ?? throw new InvalidOperationException($"{Content}: the token {token.Key} names the step {step.Name}, which no track runs");
        var run = track.StepIndex < StepsOf(track).Count && StepsOf(track)[track.StepIndex] == step && track.Run is { } r ? r : step.Required.NewRun();
        return run?.FillToken(new StepContext(this, track, step, game), token) ?? throw new InvalidOperationException($"{Content}: the step {step.Name} has no token {token.Key}");
    }

    /// <summary>A random stream of this mission for a name: its own seed and a count that the state saves (spec 2635).</summary>
    internal FastRand Stream(string name)
    {
        var counter = Rolls.FirstOrDefault(r => r.Roll == name);
        if (counter is null) Rolls.Add(counter = new RollCount { Roll = name });
        return new FastRand(Seed ^ ContentRuntimeModel.StableHash(name), (ulong)counter.Count++);
    }

    EventHandler<SimRoot>? _tick;
    EventHandler<EventArgs>? _switched;

    public override void RegisterEvents(GameRoot game, bool isLoading)
    {
        game.EventHub.Tick += _tick ??= Errors.Guarded<SimRoot>("content mission tick", OnTick);
        game.SwitchedSimulation += _switched ??= Errors.Guarded<EventArgs>("content mission system switch", OnSwitchedSimulation);
        // Spec 2630: a vanilla defeat with a content line shows that line.
        if (Plan is { } plan)
            foreach (var (step, vanilla) in VanillaLeaves(plan))
                if (step.Definition?.LineText is { } text) ContentVanillaLines.Set(vanilla, game => text.Render(t => Fill(t, game)));
        // Vanilla Sequential registers the children whose turn came.
        base.RegisterEvents(game, isLoading);
        if (Plan is null && Completion == CompletionState.InProgress)
        {
            Log.Info($"content mission {Content}: its content is gone or changed since it started, so it fails (spec 2672)");
            FailMission("content changed");
        }
    }

    /// <summary>Each vanilla defeat of the step tree with its objective.</summary>
    internal IEnumerable<(VanillaDefeatNode Node, DefeatShipsObjective Objective)> VanillaDefeats(ContentRuntime.MissionPlan plan) =>
        Leaves(plan).Where(x => x.Node is VanillaDefeatNode).Select(x => ((VanillaDefeatNode)x.Node, (DefeatShipsObjective)x.Objective));

    /// <summary>Each step that runs as a vanilla objective with a line of its own (a defeat), with that objective.</summary>
    IEnumerable<(Step Step, Objective Objective)> VanillaLeaves(ContentRuntime.MissionPlan plan) =>
        Leaves(plan).Where(x => x.Node is VanillaDefeatNode).Select(x => (((VanillaDefeatNode)x.Node).Step, x.Objective));

    IEnumerable<(StepNode Node, Objective Objective)> Leaves(ContentRuntime.MissionPlan plan) =>
        Leaves(plan.Tree.Root is SequenceNode root ? root.Items : [plan.Tree.Root], SubObjectives);

    /// <summary>The leaves of the step tree with their objectives. The step tree and the objective tree have the same shape.</summary>
    IEnumerable<(StepNode, Objective)> Leaves(IReadOnlyList<StepNode> nodes, IReadOnlyList<Objective> objectives)
    {
        if (nodes.Count != objectives.Count) throw new InvalidOperationException($"{Content}: the objective tree does not match the step tree");
        return nodes.Zip(objectives).SelectMany(x => x.First switch
        {
            SequenceNode q => Leaves(q.Items, ((SequentialObjective)x.Second).SubObjectives),
            AnyOrderNode a => Leaves(a.Branches, ((AnyOrderObjective)x.Second).SubObjectives),
            TimeLimitNode l => Leaves([l.Inner], ((TimeLimitObjective)x.Second).SubObjectives),
            var leaf => [(leaf, x.Second)],
        });
    }

    public override void UnregisterEvents(GameRoot game)
    {
        base.UnregisterEvents(game);
        game.EventHub.Tick -= _tick;
        game.SwitchedSimulation -= _switched;
    }

    void OnTick(object? sender, SimRoot sim)
    {
        if (Mission is null || Completion != CompletionState.InProgress || sim != Mission.Game.Sim || Plan is null) return;
        var game = sim.RequireGame();
        foreach (var track in Running.ToList()) RefreshLiveLines(track, game);
        if (!sim.NodeId().Equals(NodeId))
        {
            foreach (var track in Running.Where(t => t.Run is not null).ToList())
                if (Completion == CompletionState.InProgress && track.Completion == CompletionState.InProgress) track.Run!.Away(Context(track, game));
            return;
        }
        SeedItems(sim);
        // Tree order. A track that ends can start the next child of the tree; that one runs from the next tick.
        foreach (var track in Running.ToList()) RunTrack(sim, track);
    }

    /// <summary>
    /// Spec 1107: puts the item of each step with a <see cref="StepDef.Seed"/> that has not ended into the seed's ship, once, the first
    /// time that ship is live. Ships in stasis have no storage.
    /// </summary>
    void SeedItems(SimRoot sim)
    {
        foreach (var step in Ahead(Plan!).ToList())
        {
            if (step.Required.Seed is not { } seed || Seeded.Contains(step.Name) || Spawn(seed.Ship)?.Ships.FirstOrDefault() is not { } target
                || sim.Ships[target.ShipID] is not { } ship) continue;
            var item = new ID<ResourceRules>(seed.Item.Value);
            Events.Hulks.EnsureHold(ship, item);
            if (ship.Resources.AddResources(item, 1, excludeConstructionSinks: true) != 1) throw new InvalidOperationException($"{Content}: {ship.Metadata.PlainShipName} has no storage for {item}");
            Seeded.Add(step.Name);
            Log.Info($"content mission {Content}: {item} placed in {ship.Metadata.PlainShipName} for the step {step.Name}");
        }
    }

    void RunTrack(SimRoot sim, ContentSteps track)
    {
        var steps = StepsOf(track);
        var game = sim.RequireGame();
        while (track.Completion == CompletionState.InProgress && Completion == CompletionState.InProgress && track.StepIndex < steps.Count)
        {
            var step = steps[track.StepIndex];
            var def = step.Required;
            if (IsThen(step) && !Started.Contains(step.Name))
            {
                NextStep(track, StepEnd.Skipped);
                continue;
            }
            var c = new StepContext(this, track, step, game);
            if (track.Run is null)
            {
                // Spec 2661, C6: a step that reads a spawn without its objects (a spawn that failed) fails the mission with an error report.
                if (def.Reads.FirstOrDefault(r => Spawn(r) is not { } s || r.Required is ShipsSpawn or BaseSpawn && s.Ships.Count == 0) is { } empty)
                {
                    Errors.Report("content step", $"{Content}: the step {step.Name} reads the spawn {empty.Name}, which has no objects, so the mission fails");
                    FailMission("spawn missing");
                    return;
                }
                track.Run = def.NewRun() ?? throw new InvalidOperationException($"{Content}: the step {step.Name} is a vanilla objective, not a content step");
                track.Run.Start(c);
                track.Changed();
                Log.Info($"content mission {Content}: step {step.Name} starts");
            }
            var run = track.Run;
            double? clock = run.Clock(c);
            if (run.Tick(c) is not { } at)
            {
                // Spec 2636: the trigger rows after the step's tick, only while the step still runs (an arrival comes before an ambush).
                if (track.Run == run && track.Completion == CompletionState.InProgress && Completion == CompletionState.InProgress) RunTriggers(sim, c, run, clock);
                return;
            }
            Done(sim, track, step, at);
        }
        if (track.Completion == CompletionState.InProgress && Completion == CompletionState.InProgress) EndTrack(track, pay: true);
    }

    void Done(SimRoot sim, ContentSteps track, Step step, Vector2 at)
    {
        Log.Info($"content mission {Content}: step {step.Name} done");
        ContentTelemetry.Step(this, track.Track, step.Name, "done");
        // The step is done before its effects run, so an effect that throws never runs twice.
        NextStep(track, StepEnd.Done);
        Apply(sim, step.Required.OnEndEffects, new EffectPlace(at));
    }

    /// <summary>
    /// The running step is done outside its tick, in an input on every machine (a hand-over page outcome, spec 1102), so the mission goes on
    /// at once. Its end effects run now; the next step starts in the next tick, and a track with no step left ends now.
    /// </summary>
    internal void StepDone(StepContext c, Vector2 at)
    {
        if (Completion != CompletionState.InProgress || c.Track.Run is null || c.Track.Completion != CompletionState.InProgress || StepsOf(c.Track)[c.Track.StepIndex] != c.Step)
            throw new InvalidOperationException($"{Content}: the step {c.Step.Name} is done, but it does not run");
        Done(c.Game.Sim ?? throw new InvalidOperationException("no sim"), c.Track, c.Step, at);
        if (c.Track.Completion == CompletionState.InProgress && Completion == CompletionState.InProgress && c.Track.StepIndex >= StepsOf(c.Track).Count) EndTrack(c.Track, pay: true);
    }

    /// <summary>
    /// Spec 2635, 2636: runs the trigger rows of the running step in row order. OnStart fires in the first tick; Every each time the step's
    /// clock passes a multiple of its seconds since the last tick (with a first time: at that time, then each interval); AtShare once, in the first tick in which the step's share reaches it.
    /// </summary>
    void RunTriggers(SimRoot sim, StepContext c, StepRun run, double? clockBefore)
    {
        var rows = c.Def.Rows;
        if (rows.Count == 0) return;
        while (run.Fired.Count < rows.Count) run.Fired.Add(0);
        var t = c.T;
        for (int i = 0; i < rows.Count && !Ended && c.Track.Run == run; i++)
        {
            int due = rows[i] switch
            {
                OnStartRow => run.Fired[i] == 0 ? 1 : 0,
                EveryRow { First: null } every => StayModel.Due(Clock(clockBefore), Clock(run.Clock(c)), every.Seconds(t)),
                EveryRow every => Missions.Mechanics.MechanicsModel.WavesDue(Clock(clockBefore), Clock(run.Clock(c)), every.First!(t), every.Seconds(t)),
                AtShareRow share => run.Fired[i] == 0 && run.Share(c) is { } s && s >= share.Share(t) ? 1 : 0,
                var other => throw new InvalidOperationException($"{Content}: the trigger row {other.GetType().Name} has no runtime"),
            };
            for (; due > 0 && !Ended && c.Track.Run == run; due--)
            {
                run.Fired[i]++;
                Log.Info($"content mission {Content}: step {c.Step.Name} row {i} fires ({run.Fired[i]})");
                Apply(sim, rows[i].Effects, run.TriggerPlace(c));
            }
        }

        float Clock(double? value) => (float)(value ?? throw new InvalidOperationException($"{Content}: the step {c.Step.Name} has an Every row and no clock"));
    }

    void NextStep(ContentSteps track, StepEnd why)
    {
        StopStep(track, why);
        track.StepIndex++;
        track.Changed();
    }

    /// <summary>C4: the running step of the track stops. Its runtime ends once, and the track forgets it.</summary>
    void StopStep(ContentSteps track, StepEnd why)
    {
        if (track.Run is not { } run) return;
        track.Run = null;
        var game = Mission?.Game ?? throw new InvalidOperationException($"{Content}: a step stops outside a mission");
        // Content that is gone or changed has no step to give the runtime (spec 2672): only its markers go.
        if (Plan is null) Missions.MissionMarkers.Drop(game, NodeId, run.Markers);
        else run.End(Context(track, game), why);
    }

    /// <summary>
    /// Spec 2627: ends a track. With pay, the pay effects of its steps that fired pay now, at the site, also when the mission goes on;
    /// without pay, they never pay. Then vanilla runs the next child of the tree.
    /// </summary>
    void EndTrack(ContentSteps track, bool pay)
    {
        var plan = Plan ?? throw new InvalidOperationException($"{Content}: a track ends, but the content is gone or changed");
        var steps = StepsOf(track);
        var effects = Enumerable.Range(0, plan.Pays.Count).Where(i => steps.Contains(plan.Pays[i].Step)).ToHashSet();
        if (!pay)
        {
            PayFired.RemoveAll(effects.Contains);
            _why = "no_pay";
        }
        else if (Mission is { } m)
            foreach (var (reward, effect) in (Rewards ?? []).Zip(RewardEffects))
                if (effects.Contains(effect) && PayFired.Contains(effect) && !PayGiven.Contains(effect))
                {
                    reward.GiveReward(m.Game);
                    PayGiven.Add(effect);
                }
        StopStep(track, StepEnd.TrackEnded);
        track.End();
    }

    /// <summary>
    /// Tests (ms_state): Completed when every track ended and every vanilla step of the root sequence ended (a CollectPay can still wait),
    /// Failed when the mission failed. A mission of vanilla steps only (Sunside Ore) has no track.
    /// </summary>
    internal CompletionState StepsState =>
        Completion == CompletionState.Failed ? CompletionState.Failed
        : Ended && SubObjectives.All(o => o is ReceiveRewardsObjective || o.Completion != CompletionState.InProgress) ? CompletionState.Completed
        : CompletionState.InProgress;

    /// <summary>
    /// One rule for the lines of every step kind: the track rebuilds its lines when their text or state changes (a token value, a line that
    /// comes or goes). UI only. Limit: it renders the lines in each tick; revisit if a mission shows many lines.
    /// </summary>
    void RefreshLiveLines(ContentSteps track, GameRoot game)
    {
        var lines = new List<DisplayLine>();
        LinesOf(track, lines, game);
        string shown = string.Join("\n", lines.Select(l => $"{l.State}:{l.Text}")); // determinism: UI only
        if (shown == track.ShownLines) return;
        track.ShownLines = shown;
        track.Changed();
    }

    /// <summary>
    /// Tests (ms_defeat): removes the loaded ships of a spawn of this mission, by the spawn's full ID or the last part of its ID. Single
    /// player only: ships in stasis go too. In co-op a ship can still load on one machine, so only loaded ships go, as before.
    /// </summary>
    /// <summary>Tests: the state of a spawn by its full or short name.</summary>
    internal SpawnState TestSpawn(string spawn) =>
        Spawns.SingleOrDefault(s => s.Spawn == spawn || s.Spawn.EndsWith("." + spawn, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"{Content}: no spawn '{spawn}' (spawns: {string.Join(", ", Spawns.Select(s => s.Spawn))})");

    internal void TestDefeat(SimRoot sim, string spawn)
    {
        var state = TestSpawn(spawn);
        bool single = !(Run.Current is { } run && run.IsMultiplayer);
        int removed = 0;
        foreach (var a in state.Ships)
        {
            // By ID: a junk hull (a towed derelict) is no vanilla target ship.
            if ((single ? sim.Ships[a.ShipID] : a.TargetShip) is { } ship) { sim.Ships.Remove(ship, dispose: true, handleLostShip: false); removed++; }
            else if (single && sim.Stasis.FirstOrDefault(s => s.ReservedObjectID == a.ShipID) is { } stasis) { sim.Stasis.RemoveStasisSpawner(stasis); removed++; }
        }
        if (removed == 0) throw new InvalidOperationException($"{Content}: the spawn {state.Spawn} has no loaded ship; bring a player near it first");
    }

    /// <summary>Tests: the state of a step of a track: done once the track passed it, failed with the mission, else open.</summary>
    internal CompletionState TestStepState(Step step)
    {
        var track = _tracks.FirstOrDefault(t => StepsOf(t).Contains(step)) ?? throw new InvalidOperationException($"{Content}: no track runs the step {step.Name}");
        if (track.Completion == CompletionState.Completed || StepsOf(track).ToList().IndexOf(step) < track.StepIndex) return CompletionState.Completed;
        return Completion == CompletionState.Failed ? CompletionState.Failed : CompletionState.InProgress;
    }

    /// <summary>Tests: the first chance token of the running step's line, as a whole percent; -1 when it has none.</summary>
    internal int FirstChancePercent(GameRoot game) =>
        CurrentStep(CurrentTrack)?.LineText?.Tokens.FirstOrDefault(t => t.Subject is Roll) is { Subject: Roll roll } ? ContentRuntimeModel.Percent(ChanceNow(roll, game)) : -1;

    /// <summary>Tests: the offer becomes older by this many game seconds (a growing chance rises).</summary>
    internal void Age(double seconds) => OfferedAt -= seconds;

    /// <summary>Tests (ms_step): finishes the running step the way a player would. Single player.</summary>
    internal void TestStep(SimRoot sim) => TestStep(sim, CurrentTrack);

    /// <summary>Tests: finishes the running step of this track the way a player would. Single player.</summary>
    internal void TestStep(SimRoot sim, ContentSteps track) =>
        (RunOf(track, sim, start: true) ?? throw new InvalidOperationException($"{Content}: no running content step to finish")).Finish(Context(track, sim.RequireGame()));

    /// <summary>
    /// Tests (content-smoke, spec 2665): the place of the ship of this track's running step while that ship is in stasis (far from the
    /// players), so a test can bring the players to it the way a player flies there. Null: the step has no ship, or it is live.
    /// </summary>
    internal Vector2? TestShipAway(SimRoot sim, ContentSteps track) =>
        RunOf(track, sim, start: true)?.StepShip(Context(track, sim.RequireGame())) is { } target && sim.Ships[target.ShipID] is null
            ? target.DetLocation() ?? throw new InvalidOperationException($"{Content}: the ship of the running step has no place")
            : null;

    /// <summary>Tests (content-smoke, spec 2665): the Confirm orders (spec 2637) of this track's running step that a player can give now.</summary>
    internal List<int> TestConfirms(SimRoot sim, ContentSteps track)
    {
        if (RunOf(track, sim, start: false) is not { } run) return [];
        var c = Context(track, sim.RequireGame());
        return [.. c.Def.Orders.Select((row, i) => (row.Order, i)).Where(x => x.Order is ConfirmOrder && run.Enabled(c, x.Order)).Select(x => x.i)];
    }

    /// <summary>
    /// Tests (content-smoke, spec 2665): the first leaf of the step tree that runs now and that a player acts on, with its objective. A
    /// Protect leaf runs beside its branch and ends with it, so it is never the leaf to act on. Null: no such leaf runs now.
    /// </summary>
    internal (StepNode Node, Objective Objective)? TestLeaf() =>
        Leaves(Plan ?? throw new InvalidOperationException($"{Content}: the content is gone or changed"))
            .Where(x => x.Node is not VanillaProtectNode && x.Objective.Completion == CompletionState.InProgress)
            .Select(x => ((StepNode, Objective)?)x).FirstOrDefault();

    /// <summary>
    /// Tests: the runtime of the first running track. Before its first tick a field reads a fresh runtime that it does not keep, so a test
    /// field never changes the sim (co-op: one machine reads it); with start, a single-player command starts the runtime now.
    /// </summary>
    internal StepRun? CurrentRun(SimRoot sim, bool start = false) => RunOf(CurrentTrack, sim, start);

    StepRun? RunOf(ContentSteps track, SimRoot sim, bool start)
    {
        if (track.Completion != CompletionState.InProgress || track.StepIndex >= StepsOf(track).Count) return null;
        if (track.Run is not null) return track.Run;
        var run = StepsOf(track)[track.StepIndex].Required.NewRun();
        if (run is null || !start || !sim.NodeId().Equals(NodeId)) return run;
        track.Run = run;
        run.Start(Context(track, sim.RequireGame()));
        return run;
    }

    void RunRoll(SimRoot sim, Roll roll, EffectPlace near)
    {
        var def = roll.Required;
        var rand = Stream(roll.Name);
        var game = sim.RequireGame();
        var t = ContentRuntime.TunablesFor(game);
        float chance = ChanceNow(roll, game);
        float hitRoll = rand.Single(), pickRoll = rand.Single();
        var forced = Run.Current?.Test.ContentForced;
        if (Run.Current is { } cur) cur.Test.ContentForced = null;
        bool hit = forced?.Hit ?? hitRoll < chance;
        var side = hit ? def.Hit : def.Miss;
        int index = forced is { } f ? f.Outcome : ContentRuntimeModel.Pick([.. side.Select(o => o.Weight?.Invoke(t) ?? 1f)], pickRoll);
        Log.Info($"content roll {roll.Name}: chance={chance.ToString("0.000", CultureInfo.InvariantCulture)} roll={hitRoll.ToString("0.000", CultureInfo.InvariantCulture)} hit={hit} outcome={index}");
        ContentTelemetry.Roll(this, roll.Name, chance, hitRoll, hit, index);
        if (index < 0 || index >= side.Count) return;
        Apply(sim, side[index], near);
    }

    void Apply(SimRoot sim, RollOutcome outcome, EffectPlace near)
    {
        var game = sim.RequireGame();
        if (outcome.Text is { } text) Say(game, text.Render(tok => Fill(tok, game)));
        Apply(sim, outcome.Do, near);
    }

    void Apply(SimRoot sim, IReadOnlyList<Effect> effects, EffectPlace near)
    {
        if (effects.Count == 0) return;
        var game = sim.RequireGame();
        var pays = Plan!.Pays;
        var t = ContentRuntime.TunablesFor(game);
        // The place of the effects: a loot hull moves the later effects beside it.
        var at = near;
        foreach (var effect in effects)
        {
            if (Ended) return;
            switch (effect)
            {
                case EndEffect end when end.Result == Result.Fail: FailMission("outcome"); break;
                case EndEffect end: EndTracks(end.Pay); break;
                case ThenEffect then: if (!Started.Contains(then.Step.Name)) Started.Add(then.Step.Name); break;
                case PayEffect pay:
                    int index = pays.ToList().FindIndex(p => ReferenceEquals(p.Effect, pay));
                    if (index < 0) throw new InvalidOperationException($"{Content}: a pay effect that the plan does not hold");
                    PayFired.Add(index);
                    break;
                case RollEffect re: RunRoll(sim, re.Roll, at); break;
                case LootEffect loot: at = at with { At = SpawnLoot(sim, loot.Hulk, at.At) }; break;
                case TechCrateEffect tech:
                    int units = tech.Units(t);
                    if (units > 0) (ContentEffects.DropTech ?? throw new InvalidOperationException("the Tech area set no DropTech"))(sim, at.At, units);
                    Log.Info($"content mission {Content}: tech crate of {units}");
                    break;
                case SpawnEffect spawn: SpawnNow(sim, spawn.Spawn, at); break;
                case SpawnAroundEffect around:
                    var direction = Stream(around.Spawn.Name + "/around").Direction();
                    SpawnNow(sim, around.Spawn, at with { At = at.At + Vector2.FromAngle(direction) * around.Distance(t) });
                    break;
                case SpawnAheadEffect ahead:
                    float heading = at.Heading ?? throw new InvalidOperationException($"{Content}: SpawnAhead of {ahead.Spawn.Name} has no heading");
                    SpawnNow(sim, ahead.Spawn, at with { At = at.At + Vector2.FromAngle(heading) * Math.Min(ahead.Distance(t), at.Reach) });
                    break;
                case SayEffect { Kind: SayKind.Chat } chat: ChatLine(game, chat.Text); break;
                case SayEffect { Kind: SayKind.Center } say: Say(game, say.Text.Render(tok => Fill(tok, game))); break;
                case SayEffect { Kind: SayKind.Alert } alert: Alert(game, alert.Text.Render(tok => Fill(tok, game))); break;
                // UI and audio only, like a hunter wave alert.
                case AlarmEffect: Run.OnNextFrame(() => App.Audio.Play(GameApp.Rules.CareerMode.Wanted.WantedAlertSound, AudioGroups.Interface)); break;
                case RememberEffect remember: Remember(sim, remember); break;
                default: throw new InvalidOperationException($"{Content}: the effect {effect.GetType().Name} has no runtime");
            }
        }
        OnDisplayLinesChanged();
    }

    /// <summary>
    /// Spec 2501: a memory of the first ship of the spawn. Only a live ship has the name and the team that a memory keeps; a ship that is
    /// not live gets an error report, and the mission goes on (C6).
    /// </summary>
    void Remember(SimRoot sim, RememberEffect remember)
    {
        var run = Run.Current is { } r && r.Game == sim.RequireGame() ? r : throw new InvalidOperationException("content memories exist only in a run");
        if (SpawnOf(remember.Ship).Ships.FirstOrDefault()?.TargetShip is not { } ship)
        {
            Errors.Report("content memory", $"{Content}: the memory {remember.Kind} of {remember.Ship.Name} has no live ship", null);
            return;
        }
        Events.Memories.Record(run, sim, remember.Kind, ship);
        Log.Info($"content mission {Content}: remembers {remember.Kind} with {ship.Metadata.PlainShipName}");
    }

    /// <summary>
    /// Spec 2678: spawns a loot hulk at the place, or farther along the line from the nearest human ship when that ship is closer than its
    /// radius + 1,000, so the hull never spawns into a player ship. Returns where it spawned.
    /// </summary>
    Vector2 SpawnLoot(SimRoot sim, HulkId hulk, Vector2 near)
    {
        const float Clearance = 1000f;
        var spot = near;
        if (SimQueries.NearestHumanShip(sim, near) is { } finder)
        {
            var from = finder.DetWorldCenter;
            float gap = finder.DetWorldBoundingCircle.Radius + Clearance, d = from.DistanceTo(near);
            if (d < gap) spot = from + (d > 1f ? (near - from) / d : new Vector2(1f, 0f)) * gap;
        }
        var run = Run.Current is { } r && r.Game == sim.RequireGame() ? r : throw new InvalidOperationException("content loot spawns only in a run");
        Events.Hulks.SpawnSignalWreck(run, sim, Events.Hulks.Kind(hulk.Value), spot);
        Log.Info($"content mission {Content}: loot {hulk.Value}");
        return spot;
    }

    /// <summary>
    /// C6: spawns an outcome spawn. A spawn that throws or makes no ships in this call gets an error report, and the mission goes on, as the
    /// missions before content did. It is not tried again: a retry would run the roll and its effects again. Ships that it made before the
    /// error stay in its state. A step that reads the spawn fails the mission when the spawn has no ships (RunTrack).
    /// </summary>
    void SpawnNow(SimRoot sim, Spawn spawn, EffectPlace place)
    {
        try { TrySpawn(sim, spawn, place); }
        catch (Exception ex) { Errors.Report("content spawn", $"{Content}: the spawn {spawn.Name} failed: {ex.Message}", ex); }
    }

    void TrySpawn(SimRoot sim, Spawn spawn, EffectPlace place)
    {
        var near = place.At;
        var state = StateOf(spawn);
        // A state with no objects yet (new, or made by a Boost order) takes the place of this spawn.
        if (state.Ships.Count == 0 && state.Markers.Count == 0) state.Location = near;
        var rand = Stream(spawn.Name);
        var before = ShipIds(sim).ToHashSet();
        var root = spawn.Required.Anchor == Anchor.Fleet
            ? (SimQueries.NearestHumanShip(sim, near) ?? throw new InvalidOperationException($"{Content}: no human ship for the spawn {spawn.Name}")).DetWorldCenter
            : near;
        int count = 0;
        // A wave can want no ship: its raiders are at their live cap. Another spawn wants at least one.
        int wanted = 1;
        try
        {
            if (spawn.Required is WaveSpawn wave) wanted = SpawnWave(sim, spawn, state, wave, place with { At = root });
            else ContentRuntime.Generator(spawn).Generate(sim, rand, loadInstantly: true, rootLoc: root);
        }
        finally
        {
            var spawned = ShipIds(sim).Where(id => !before.Contains(id)).Order().ToList();
            count = spawned.Count;
            state.AddShips(sim.RequireGame(), sim.NodeId(), spawned);
            Log.Info($"content mission {Content}: spawned {spawn.Name}, {count} ships");
            ContentTelemetry.Spawn(this, spawn.Name, count);
        }
        if (count < wanted) throw new InvalidOperationException($"the spawn {spawn.Name} made {count} of {wanted} ships");
    }

    /// <summary>
    /// Spec 1882: a wave of the mission's raiders (<see cref="WaveSpawn"/>), near the heading of the place, else near a direction from
    /// the mission's stream. The ship picks and places draw from sim.Rand, as the raids of the missions before content did. Returns how many
    /// ships it spawned.
    /// </summary>
    int SpawnWave(SimRoot sim, Spawn spawn, SpawnState state, WaveSpawn wave, EffectPlace place)
    {
        var w = wave.Size(ContentRuntime.TunablesFor(sim.RequireGame()));
        float heading = wave.From is { } from ? place.At.DirectionTo(SpawnOf(from).Location) : place.Heading ?? Stream(spawn.Name + "/heading").Direction();
        // Spec 2637: Boost orders since the last wave add ships, live room and tiers to this one.
        float boostShips = state.BoostShips, boostTiers = state.BoostTiers;
        (state.Boosts, state.BoostShips, state.BoostTiers) = (0, 0f, 0f);
        var tags = wave.Tags.Select(t => new ID<SimObjectSpawner>(t.Value)).Prepend(new ID<SimObjectSpawner>(ContentRuntime.SpawnTag(spawn)))
            .Concat(wave.Wants is null ? [] : [Missions.IWaveFocus.Tag]).ToArray();
        int ships = Missions.Mechanics.MechanicsModel.WaveShipCount(w.ShipsBase + boostShips, w.ShipsPerTier, Tier, 0, int.MaxValue);
        int shipTier = Missions.Mechanics.MechanicsModel.WaveShipTier(w.TierBase + boostTiers, w.TierPerTier, Tier, w.TierMax);
        int maxLive = w.MaxLive + (int)MathF.Ceiling(boostShips);
        if (boostShips > 0f || boostTiers > 0f) Log.Info($"content mission {Content}: {spawn.Name} boosted by {boostShips:0.##} ships and {boostTiers:0.##} tiers");
        var picked = new List<BuiltinShipRules>();
        int count = Missions.Mechanics.WaveSpawns.SpawnCapped(sim, place.At, heading, ships, maxLive, shipTier, [.. w.ShipTags.Select(x => x.Value)], Raiders(sim), tags, w.Min, w.Max,
            w.NearTier ? Missions.Mechanics.TierPick.Near : Missions.Mechanics.TierPick.Lower, runner: wave.Ai == WaveAi.Runner, picked);
        state.HullsAboveTier = Math.Max(state.HullsAboveTier, picked.Select(b => (b.Tier ?? shipTier) - shipTier).DefaultIfEmpty(0).Max());
        return count;
    }

    /// <summary>Spec 36, 137: a wave ship of this mission whose wave wants a target (WaveSpawn.Wants) values that target with the wave's factor.</summary>
    public float WaveFocus(GameRoot game, Ship wave, Ship target)
    {
        if (Completion != CompletionState.InProgress || Plan is not { } plan) return 0f;
        foreach (var state in Spawns)
            if (plan.WaveFoci.TryGetValue(state.Spawn, out var wants) && state.Ships.Any(a => a.ShipID == wave.UniqueID)
                && Spawn(wants.Target) is { Ships: [var first, ..] } && first.ShipID == target.UniqueID)
                return wants.Factor(ContentRuntime.TunablesFor(game));
        return 0f;
    }

    /// <summary>The allegiance of the mission's raiders (its waves and its guard raids): one unique allegiance, made at its first use.</summary>
    internal int Raiders(SimRoot sim)
    {
        if (RaidAllegiance == 0) RaidAllegiance = ((CareerSimModeManager)sim.Mode).AllocUniquePlayerIndex();
        return RaidAllegiance;
    }

    /// <summary>Every ship of the system: live ships and ships in stasis (a spawn far from the players starts in stasis).</summary>
    static IEnumerable<ObjectID> ShipIds(SimRoot sim) =>
        Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i].UniqueID).Concat(sim.Stasis.Select(s => s.ReservedObjectID));

    /// <summary>Removes the markers of a spawn of this mission (spec 2671).</summary>
    internal void RemoveMarkers(SimRoot sim, SpawnState place)
    {
        foreach (var id in place.Markers)
            if (sim.Doodads[id] is POIDoodad poi) sim.Doodads.Remove(poi, dispose: true);
    }

    void OnSwitchedSimulation(object? sender, EventArgs e)
    {
        if (Mission is null || Completion != CompletionState.InProgress || Mission.Game.CurrentMapNode.UniqueID.Equals(NodeId)) return;
        foreach (var track in Running.ToList())
        {
            if (Completion != CompletionState.InProgress) return;
            switch (CurrentStep(track)?.LeavePolicy)
            {
                case Leave.EndWithoutPay: EndTrack(track, pay: false); break;
                case Leave.Fail: FailMission("left"); break;
                case Leave.Skip:
                    var steps = StepsOf(track);
                    Log.Info($"content mission {Content}: step {steps[track.StepIndex].Name} skipped, the players left");
                    ContentTelemetry.Step(this, track.Track, steps[track.StepIndex].Name, "skipped");
                    NextStep(track, StepEnd.Skipped);
                    // The players are away, so the tick does not run: when no started step is left, the track ends now.
                    if (steps.Skip(track.StepIndex).All(s => IsThen(s) && !Started.Contains(s.Name))) EndTrack(track, pay: true);
                    break;
            }
        }
    }

    /// <summary>
    /// Spec 2633: End ends every content track of the mission that has not ended, also the tracks whose turn did not come; vanilla then
    /// runs the rest of the tree (the checks allow End(Success) only where that is CollectPay or nothing). Without pay, no pay effect
    /// pays.
    /// </summary>
    void EndTracks(bool pay)
    {
        foreach (var track in _tracks.Where(t => t.Completion == CompletionState.InProgress).ToList()) EndTrack(track, pay);
    }

    /// <summary>Why the mission ended without pay or failed, for the telemetry event content.end. Not saved: telemetry only.</summary>
    string _why = "";

    /// <summary>Spec 1103: a step failed the mission because it lost its ship, its target or its item.</summary>
    [Serialize(Optional = true)] public bool TargetLost { get; private set; }

    /// <summary>
    /// Spec 2627: vanilla Sequential calls this when the last child ends. Each track paid when it ended, so this gives no reward
    /// (vanilla Complete() gives all of them); rewards of pay effects that never fired go away, so the mission log shows what paid.
    /// </summary>
    public override void Complete()
    {
        var rewards = Rewards?.ToList() ?? [];
        for (int i = 0; i < rewards.Count; i++)
            if (!PayFired.Contains(RewardEffects.ElementAtOrDefault(i))) RemoveReward(rewards[i]);
        if (PayFired.Except(PayGiven).Any()) throw new InvalidOperationException($"{Content}: pay effects fired, but no track paid them");
        IsActive = false;
        Completion = CompletionState.Completed;
        OnDisplayLinesChanged();
        string result = _why == "no_pay" ? "no_pay" : "completed";
        // Spec 2665: tools/content-coverage.py reads this line.
        Log.Info($"content mission {Content}: ends ({result})");
        ContentTelemetry.End(this, result, "");
    }

    /// <summary>Vanilla Sequential calls this when a child fails; the content calls it through <see cref="FailMission"/>.</summary>
    public override void Fail()
    {
        foreach (var track in _tracks.Where(t => t.Completion == CompletionState.InProgress)) StopStep(track, StepEnd.Failed);
        base.Fail();
        ContentTelemetry.End(this, "failed", _why.Length > 0 ? _why : "objective");
    }

    void FailMission(string why)
    {
        Log.Info($"content mission {Content}: fails ({why})");
        _why = why;
        Fail();
    }

    /// <summary>
    /// A step fails the mission (spec 2632), with a line that tells the players why. <paramref name="targetLost"/>: the mission lost its
    /// ship, its target or its item (a chain stage reads this as the result "lost", spec 1103).
    /// </summary>
    internal void Fail(GameRoot game, string why, Text? text, bool targetLost)
    {
        TargetLost = targetLost;
        FailMission(why);
        if (text is not null) Say(game, text.Render(tok => Fill(tok, game)));
    }

    /// <summary>A line in the chat only, filled for this mission now.</summary>
    internal void ChatLine(GameRoot game, Text text)
    {
        string line = text.Render(tok => Fill(tok, game));
        Run.OnNextFrame(() => UxKit.Guard("content chat line", () => UxKit.ChatLine(game, line)));
    }

    static void Say(GameRoot game, string line) =>
        Run.OnNextFrame(() => UxKit.Guard("content line", () => { game.Gui.ShowAreaName(line); UxKit.ChatLine(game, line); }));

    static void Alert(GameRoot game, string line) =>
        Run.OnNextFrame(() => UxKit.Guard("content alert", () => { UxKit.ChatLine(game, line); UxKit.Banner(game, line, Cosmoteer.Gui.WidgetRules.Instance.BadTextColor); }));
}
