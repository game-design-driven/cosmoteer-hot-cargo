using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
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
using HotCargo.Ux;

namespace HotCargo.Content;

/// <summary>
/// Spec 2630: the one objective that runs the steps of a content mission (all steps but the last <see cref="Steps.CollectPay"/>,
/// which is vanilla ReceiveRewards). It saves the content ID and the state, never the definition (spec 2672).
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoContent")]
internal sealed class ContentObjective : Objective, Missions.IMissionMarkers
{
    [ReflectiveSerialization(Explicit = true)]
    [SerialDerivedType(TypeName = "HotCargoContent")]
    [TrackMultipleReferences]
    [ReflectivePortableHashing(Explicit = true)]
    public sealed class Spawner : ObjectiveSpawner
    {
        /// <summary>The full content ID of the mission.</summary>
        [Serialize, PortableHash] public string Content = "";
        /// <summary>The track of the mission that this objective runs (spec 2633).</summary>
        [Serialize(Optional = true), PortableHash] public int Track;

        public override Objective? CreateObjectiveImpl(SimRoot sim, VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, out bool invalid)
        {
            var plan = ContentRuntime.Plan(Content);
            var game = sim.RequireGame();
            double now = Run.Current is { } run && run.Game == game ? run.State.GameSeconds : 0;
            if (Track < 0 || Track >= plan.Tracks.Count) throw new InvalidOperationException($"{Content}: no track {Track}; the mission has {plan.Tracks.Count}");
            var objective = new ContentObjective(Content, plan.Hash, sim.NodeId(), Track);
            // Track 0 holds the state that every track of the mission shares (spec 2633); the others read it from track 0.
            // Only track 0 keeps the state, so only track 0 draws its seed; the other tracks read the spawns for their tier only.
            var shared = new MissionState { Seed = Track == 0 ? rand.UInt64() : 0, OfferedAt = now };
            foreach (var spawn in plan.OfferSpawns)
            {
                // A group places its children and leaves no object of its own.
                if (spawn.Required is GroupSpawn) continue;
                // This offer group spawned the objects with the spawn's tag. A spawn with a chance, or below one, can be missing.
                if (!objects.TryGetValue(new ID<SimObjectSpawner>(ContentRuntime.SpawnTag(spawn)), out var list) || list.Count == 0)
                {
                    if (plan.OptionalSpawns.Contains(spawn)) continue;
                    invalid = true;
                    return null;
                }
                var state = new SpawnState { Spawn = spawn.Name, Location = list[^1].Location.Center };
                if (spawn.Required is ShipsSpawn)
                    state.Ships.AddRange(list.Select(o => new ObjectiveTargetShip(game, sim.NodeId(), o.UniqueID ?? throw new InvalidOperationException($"{spawn.Name}: a ship without an ID"))));
                else state.Marker = list[^1].UniqueID;
                shared.Spawns.Add(state);
            }
            if (Track == 0) objective.Own = shared;
            int tier = Math.Max(1, ((CareerSimModeManager)sim.Mode).TierFields.GetTier(shared.Spawns.Count > 0 ? shared.Spawns[0].Location : loc));
            var t = ContentRuntime.TunablesFor(game);
            var pays = plan.Tracks[Track].Pays;
            for (int i = 0; i < pays.Count; i++)
                foreach (var pay in pays[i].Effect.Pay)
                    if (ContentRuntime.CreateReward(pay, mission, rand, objects, loc, tier, t) is { } reward)
                    {
                        objective.AddReward(reward);
                        objective.RewardEffects.Add(i);
                    }
            invalid = false;
            return objective;
        }
    }

    /// <summary>A spawn of this mission instance: where it is, its marker, and its ships (spec 2617).</summary>
    [ReflectiveSerialization(Explicit = true)]
    internal sealed class SpawnState
    {
        [Serialize] public string Spawn = "";
        [Serialize] public Vector2 Location;
        [Serialize(Optional = true)] public ObjectID? Marker;
        [Serialize(Optional = true)] public List<ObjectiveTargetShip> Ships = [];
    }

    /// <summary>
    /// Spec 2633: the state that every track of a mission shares: the roll seed and counts, the offer time, the steps that outcomes
    /// started, and the spawns. Track 0 holds it, so one objective saves it and hashes it.
    /// </summary>
    [ReflectiveSerialization(Explicit = true)]
    internal sealed class MissionState
    {
        [Serialize] public ulong Seed;
        /// <summary>Run game seconds at the offer: the start of a growing chance (spec 2635).</summary>
        [Serialize] public double OfferedAt;
        /// <summary>Full IDs of the steps that an outcome started (Outcomes.Then).</summary>
        [Serialize(Optional = true)] public List<string> Started = [];
        [Serialize(Optional = true)] public List<SpawnState> Spawns = [];
        [Serialize(Optional = true)] public List<RollCount> Rolls = [];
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
    /// <summary>The track of the mission that this objective runs (spec 2633).</summary>
    [Serialize(Optional = true)] public int Track { get; private set; }
    /// <summary>The index of the running step in the track.</summary>
    [Serialize(Optional = true)] public int StepIndex { get; private set; }
    /// <summary>The shared state of the mission; only track 0 holds it.</summary>
    [Serialize(Optional = true)] internal MissionState? Own { get; private set; }
    /// <summary>For each reward of this objective, in order, the index of the pay effect that adds it.</summary>
    [Serialize(Optional = true)] public List<int> RewardEffects { get; private set; } = [];
    /// <summary>The pay effects that fired.</summary>
    [Serialize(Optional = true)] public List<int> PayFired { get; private set; } = [];

    public override string ScriptTypeName => "HotCargoContent";

    /// <summary>Only track 0 names the markers, so each marker has one owner.</summary>
    IEnumerable<ObjectID> Missions.IMissionMarkers.MarkerIds => (Own?.Spawns ?? []).Where(s => s.Marker is not null).Select(s => s.Marker!.Value);

    ContentObjective(string content, string hash, ObjectID nodeId, int track)
    {
        Track = track;
        Content = content;
        DefinitionHash = hash;
        NodeId = nodeId;
    }

    ContentObjective? _owner;

    /// <summary>The shared state: this objective's own on track 0, else track 0's of the same mission.</summary>
    MissionState Shared => Own ?? (_owner ??= OwnerTrack()).Own ?? throw new InvalidOperationException($"{Content}: track 0 holds no shared state");

    ContentObjective OwnerTrack()
    {
        var all = new List<Objective>();
        foreach (var o in (Mission ?? throw new InvalidOperationException($"{Content} track {Track}: no mission yet, so no shared state")).Objectives) o.GetObjectives(all);
        return all.OfType<ContentObjective>().FirstOrDefault(o => o.Content == Content && o.Own is not null)
            ?? throw new InvalidOperationException($"{Content} track {Track}: the mission has no track 0");
    }

    /// <summary>True for a step that an outcome starts (Outcomes.Then): it waits for that outcome, and the track passes it without one.</summary>
    bool IsThen(Step step) => Plan?.Tree.ThenSteps.Contains(step) == true;

    ulong Seed => Shared.Seed;
    double OfferedAt => Shared.OfferedAt;
    List<string> Started => Shared.Started;
    internal List<SpawnState> Spawns => Shared.Spawns;
    List<RollCount> Rolls => Shared.Rolls;

    [GenericConstructor]
    ContentObjective(GenericSerialReader reader) => reader.ReflectiveRead(this);

    /// <summary>The plan, or null when the content is gone or changed since this mission started (spec 2672).</summary>
    ContentRuntime.MissionPlan? Plan => ContentRuntime.TryPlan(Content) is { } p && p.Hash == DefinitionHash ? p : null;

    /// <summary>The steps of this objective's track; empty when the content is gone or changed.</summary>
    IReadOnlyList<Step> Steps => Plan is { } p ? p.Tracks[Track].Steps : [];

    StepDef? CurrentStep => StepIndex < Steps.Count ? Steps[StepIndex].Definition : null;

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        // Spec 2672: every saved value of the objective and of its shared state, so a new field can never be missing here.
        ContentIntegrity.Add(iHash, this);
    }

    public override int GetTypeIntegrityHash() => 0x4843_434E; // "HCCN"

    public override Range<int>? GetTierRange(SimRoot curSim) => null;

    public override MapNode? GetFirstMapNode(GameRoot game) => game.Map.Nodes[NodeId];

    /// <summary>
    /// Spec 1972, 2293: the area of the running step for the mission's shared map ring. A reach: its place (a ship place moves with its
    /// ship), with the reach radius; the place's own marker covers it, so no second ring shows. A content defeat: the middle of the live
    /// ships, so the map shows the fight.
    /// </summary>
    public override Circle? GetAreaLocation(GameRoot game)
    {
        if (Completion != CompletionState.InProgress || game.Sim?.MapNode?.UniqueID != NodeId) return null;
        switch (CurrentStep)
        {
            case ReachStep r when Spawn(r.Place) is { } place:
                return new Circle(place.Ships.Select(a => a.DetLocation()).OfType<Vector2>().FirstOrDefault(place.Location), r.Radius);
            case DefeatStep d when Spawn(d.Target) is { } target:
                var live = target.Ships.Where(a => a.IsAlive).Select(a => a.DetLocation()).OfType<Vector2>().ToList();
                if (live.Count == 0) return null;
                var center = new Vector2(live.Average(v => v.X), live.Average(v => v.Y));
                // Limit: a fixed margin around the spread of the ships. Revisit if a defeat spawn spreads wider than a ring reads well.
                return new Circle(center, live.Max(v => v.DistanceTo(center)) + 1500f);
            default:
                return null;
        }
    }

    public override bool IsShipAssociated(MetaShip ship) =>
        Completion == CompletionState.InProgress && CurrentStep is DefeatStep d && Spawn(d.Target)?.Ships.Any(a => a.TargetMetaShip == ship) == true;

    public override bool IsPOIAssociated(POIDoodad poi) =>
        Completion == CompletionState.InProgress && Spawns.Any(s => s.Marker == poi.UniqueID);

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
        if (Plan is not { } plan) return;
        var pays = plan.Tracks[Track].Pays;
        var rewards = Rewards ?? [];
        for (int i = 0; i < rewards.Count; i++)
        {
            int effect = RewardEffects.ElementAtOrDefault(i);
            var pay = pays[effect];
            int stepIndex = Steps.ToList().IndexOf(pay.Step);
            bool canFire = stepIndex >= StepIndex && (!IsThen(pay.Step) || Started.Contains(pay.Step.Name))
                           && (pay.FirstRoll is null || !Rolls.Any(r => r.Roll == pay.FirstRoll.Name && r.Count > 0));
            if (!PayFired.Contains(effect) && !canFire) continue;
            rewards[i].GetDisplayLines(lines, game, implicitFame);
            if (rewards[i] is FameReward fame) implicitFame?.Remove(fame.MaxFame);
        }
    }

    public override void GetDisplayLinesImpl(List<DisplayLine> lines, GameRoot game, CompletionState parentState)
    {
        // The running step, or the last step that ran: a hidden step that no outcome started never shows.
        int index = Math.Min(StepIndex, Steps.Count - 1);
        while (index >= 0 && IsThen(Steps[index]) && !Started.Contains(Steps[index].Name)) index--;
        if (index < 0) return;
        var def = Steps[index].Definition;
        if (def?.LineText is not { } text) return;
        // Live text: a growing chance or a count changes while the offer or the log shows it.
        lines.Add(new DisplayLine { Text = new LiveText(() => text.Render(t => Fill(t, game))), State = Completion });
    }

    /// <summary>Spec 2618: the value of a token for this mission now.</summary>
    string Fill(Token token, GameRoot game) => token.Key switch
    {
        "mission_system" => game.Map.Nodes[NodeId]?.Name ?? "",
        "chance" when token.Subject is Roll roll => ContentRuntimeModel.Percent(ChanceNow(roll, game)).ToString(CultureInfo.InvariantCulture) + "%",
        "defeated" when token.Subject is Spawn spawn && this.Spawn(spawn) is { } s =>
            string.Create(CultureInfo.InvariantCulture, $"{s.Ships.Count(a => !a.IsAlive)}/{s.Ships.Count}"),
        "defeated" => "0/0",
        "ship" when token.Subject is Spawn spawn && this.Spawn(spawn) is { Ships: [var first, ..] } => first.GetXmlTargetName(game.Sim),
        "crates" => Run.Current is { } run ? run.State.FleetTech.ToString(CultureInfo.InvariantCulture) : "",
        _ => throw new InvalidOperationException($"content token {token.Key} has no value here ({Content})"),
    };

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

    /// <summary>Spec 38: the risk chance of a mission now, from its content objective that runs the risk roll. Null: no risk roll.</summary>
    internal static float? RiskOf(VanillaMission m)
    {
        var all = new List<Objective>();
        foreach (var o in m.Objectives) o.GetObjectives(all);
        foreach (var o in all.OfType<ContentObjective>())
            if (o.Plan is { Definition.Risk: { } risk } plan && plan.Tracks[o.Track].Steps.Any(s => s.Required.OnEndEffects.OfType<RollEffect>().Any(r => r.Roll == risk)))
                return o.ChanceNow(risk, m.Game);
        return null;
    }

    SpawnState? Spawn(Spawn spawn) => Spawns.FirstOrDefault(s => s.Spawn == spawn.Name);

    EventHandler<SimRoot>? _tick;
    EventHandler<EventArgs>? _switched;

    public override void RegisterEvents(GameRoot game, bool isLoading)
    {
        game.EventHub.Tick += _tick ??= Errors.Guarded<SimRoot>("content mission tick", OnTick);
        game.SwitchedSimulation += _switched ??= Errors.Guarded<EventArgs>("content mission system switch", OnSwitchedSimulation);
        if (Plan is null && Completion == CompletionState.InProgress)
        {
            Log.Info($"content mission {Content}: its content is gone or changed since it started, so it fails (spec 2672)");
            FailMission("content changed");
        }
    }

    public override void UnregisterEvents(GameRoot game)
    {
        game.EventHub.Tick -= _tick;
        game.SwitchedSimulation -= _switched;
    }

    /// <summary>The percent of the shown chance lines. UI state, not saved: a new percent rebuilds the lines.</summary>
    int _shown = -1;

    void OnTick(object? sender, SimRoot sim)
    {
        if (Mission is null || Completion != CompletionState.InProgress || sim != Mission.Game.Sim || Plan is not { } plan) return;
        RefreshLiveLines(sim.RequireGame());
        if (!sim.NodeId().Equals(NodeId)) return;
        while (Completion == CompletionState.InProgress && StepIndex < Steps.Count)
        {
            var step = Steps[StepIndex];
            var def = step.Required;
            if (IsThen(step) && !Started.Contains(step.Name))
            {
                StepIndex++;
                continue;
            }
            if (Done(sim, def) is not { } at) return;
            Log.Info($"content mission {Content}: step {step.Name} done");
            ContentTelemetry.Step(this, step.Name, "done");
            // The step is done before its effects run, so an effect that throws never runs twice.
            StepIndex++;
            OnDisplayLinesChanged();
            Apply(sim, def.OnEndEffects, at);
        }
        if (Completion == CompletionState.InProgress) CompleteWithPay();
    }

    void RefreshLiveLines(GameRoot game)
    {
        if (CurrentStep?.LineText is not { } text) return;
        int percent = text.Tokens.Where(t => t.Subject is Roll).Sum(t => ContentRuntimeModel.Percent(ChanceNow((Roll)t.Subject!, game)));
        if (percent == _shown) return;
        _shown = percent;
        OnDisplayLinesChanged();
    }

    /// <summary>The place where the step ended, or null while it runs.</summary>
    Vector2? Done(SimRoot sim, StepDef def)
    {
        switch (def)
        {
            case ReachStep reach:
            {
                if (Spawn(reach.Place) is not { } place) throw new InvalidOperationException($"{Content}: the place {reach.Place.Name} has no spawn state");
                // A ship place moves with its live ship. When its ships are all gone, the step ends at their last place (the players
                // killed the target from afar).
                bool gone = place.Ships.Count > 0 && !place.Ships.Any(a => a.IsAlive);
                Follow(place);
                // Limit: the distance is center to center, like the objectives it replaces. Hull distance comes with Measure (spec 2631).
                var ship = SimQueries.NearestHumanShip(sim, place.Location);
                if (!gone && (ship is null || ship.DetWorldCenter.DistanceTo(place.Location) > reach.Radius)) return null;
                RemoveMarker(sim, place);
                return gone ? place.Location : ship!.DetWorldCenter;
            }
            case DefeatStep defeat:
            {
                if (Spawn(defeat.Target) is not { } s || s.Ships.Any(a => a.IsAlive)) return null;
                return s.Location;
            }
            default:
                throw new InvalidOperationException($"{Content}: the step kind {def.GetType().Name} has no runtime");
        }
    }

    /// <summary>A ship place moves with its first loaded ship; a ship in stasis keeps its last place.</summary>
    static void Follow(SpawnState place)
    {
        if (place.Ships.FirstOrDefault(a => a.TargetShip is not null)?.TargetShip is { } ship) place.Location = ship.DetWorldCenter;
    }

    /// <summary>Tests (ms_defeat): removes the loaded ships of a spawn of this mission, by the spawn's full ID or the last part of its ID.</summary>
    internal void TestDefeat(SimRoot sim, string spawn)
    {
        var state = Spawns.SingleOrDefault(s => s.Spawn == spawn || s.Spawn.EndsWith("." + spawn, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"{Content}: no spawn '{spawn}' (spawns: {string.Join(", ", Spawns.Select(s => s.Spawn))})");
        int removed = 0;
        foreach (var a in state.Ships)
            if (a.TargetShip is { } ship) { sim.Ships.Remove(ship, dispose: true, handleLostShip: false); removed++; }
        if (removed == 0) throw new InvalidOperationException($"{Content}: the spawn {state.Spawn} has no loaded ship; bring a player near it first");
    }

    /// <summary>Tests: the first chance token of the running step's line, as a whole percent; -1 when it has none.</summary>
    internal int FirstChancePercent(GameRoot game) =>
        CurrentStep?.LineText?.Tokens.FirstOrDefault(t => t.Subject is Roll) is { Subject: Roll roll } ? ContentRuntimeModel.Percent(ChanceNow(roll, game)) : -1;

    /// <summary>Tests: the offer becomes older by this many game seconds (a growing chance rises).</summary>
    internal void Age(double seconds) => Shared.OfferedAt -= seconds;

    /// <summary>Tests (ms_step): finishes the running step the way a player would. Single player.</summary>
    internal void TestStep(SimRoot sim)
    {
        switch (CurrentStep)
        {
            case ReachStep r:
                var place = Spawn(r.Place) ?? throw new InvalidOperationException($"{Content}: the place {r.Place.Name} has no spawn state");
                Follow(place);
                var player = SimQueries.NearestHumanShip(sim, place.Location) ?? throw new InvalidOperationException("no human ship");
                Dev.Autotest.Teleport(player, Dev.Autotest.ClearSpotNear(sim, place.Location, 200f, player.WorldBoundingRadius));
                break;
            case DefeatStep d:
                foreach (var a in Spawn(d.Target)?.Ships ?? [])
                    if (a.TargetShip is { } ship) sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
                break;
            default:
                throw new InvalidOperationException($"{Content}: no running step to finish");
        }
    }

    /// <summary>Tests (ms_when): the side and outcome of the next roll, instead of the draw.</summary>
    internal static (bool Hit, int Outcome)? Forced;

    void RunRoll(SimRoot sim, Roll roll, Vector2 near)
    {
        var def = roll.Required;
        var counter = Rolls.FirstOrDefault(r => r.Roll == roll.Name);
        if (counter is null) Rolls.Add(counter = new RollCount { Roll = roll.Name });
        var rand = new FastRand(Seed ^ ContentRuntimeModel.StableHash(roll.Name), (ulong)counter.Count++);
        var game = sim.RequireGame();
        var t = ContentRuntime.TunablesFor(game);
        float chance = ChanceNow(roll, game);
        float hitRoll = rand.Single(), pickRoll = rand.Single();
        var forced = Forced;
        Forced = null;
        bool hit = forced?.Hit ?? hitRoll < chance;
        var side = hit ? def.Hit : def.Miss;
        int index = forced is { } f ? f.Outcome : ContentRuntimeModel.Pick([.. side.Select(o => o.Weight?.Invoke(t) ?? 1f)], pickRoll);
        Log.Info($"content roll {roll.Name}: chance={chance.ToString("0.000", CultureInfo.InvariantCulture)} roll={hitRoll.ToString("0.000", CultureInfo.InvariantCulture)} hit={hit} outcome={index}");
        ContentTelemetry.Roll(this, roll.Name, chance, hitRoll, hit, index);
        if (index < 0 || index >= side.Count) return;
        Apply(sim, side[index], near);
    }

    void Apply(SimRoot sim, RollOutcome outcome, Vector2 near)
    {
        var game = sim.RequireGame();
        if (outcome.Text is { } text) Say(game, text.Render(tok => Fill(tok, game)));
        Apply(sim, outcome.Do, near);
    }

    void Apply(SimRoot sim, IReadOnlyList<Effect> effects, Vector2 near)
    {
        if (effects.Count == 0) return;
        var game = sim.RequireGame();
        var pays = Plan!.Tracks[Track].Pays;
        var t = ContentRuntime.TunablesFor(game);
        // The place of the effects: a loot hull moves the later effects beside it.
        var at = near;
        foreach (var effect in effects)
        {
            if (Completion != CompletionState.InProgress) return;
            switch (effect)
            {
                case EndEffect end when end.Result == Result.Fail: FailMission("outcome"); break;
                case EndEffect end: EndAllTracks(end.Pay); break;
                case ThenEffect then: if (!Started.Contains(then.Step.Name)) Started.Add(then.Step.Name); break;
                case PayEffect pay:
                    int index = pays.ToList().FindIndex(p => ReferenceEquals(p.Effect, pay));
                    if (index < 0) throw new InvalidOperationException($"{Content}: a pay effect outside track {Track}");
                    PayFired.Add(index);
                    break;
                case RollEffect re: RunRoll(sim, re.Roll, at); break;
                case LootEffect loot: at = SpawnLoot(sim, loot.Hulk, at); break;
                case TechCrateEffect tech:
                    int units = tech.Units(t);
                    if (units > 0) (ContentEffects.DropTech ?? throw new InvalidOperationException("the Tech area set no DropTech"))(sim, at, units);
                    Log.Info($"content mission {Content}: tech crate of {units}");
                    break;
                case SpawnEffect spawn: SpawnNow(sim, spawn.Spawn, at); break;
                // UI and audio only, like a hunter wave alert.
                case AlarmEffect: Run.OnNextFrame(() => App.Audio.Play(GameApp.Rules.CareerMode.Wanted.WantedAlertSound, AudioGroups.Interface)); break;
                default: throw new InvalidOperationException($"{Content}: the effect {effect.GetType().Name} has no runtime");
            }
        }
        OnDisplayLinesChanged();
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
    /// Spawns an outcome spawn. A spawn that throws or makes no ships fails the mission once, with an error report: a retry in the next
    /// tick would run the roll and its effects again. Ships that it made before the error stay in its state.
    /// </summary>
    void SpawnNow(SimRoot sim, Spawn spawn, Vector2 near)
    {
        try { TrySpawn(sim, spawn, near); }
        catch (Exception ex)
        {
            Errors.Report("content spawn", $"{Content}: the spawn {spawn.Name} failed, so the mission fails: {ex.Message}", ex);
            FailMission("spawn failed");
        }
    }

    void TrySpawn(SimRoot sim, Spawn spawn, Vector2 near)
    {
        var state = Spawn(spawn) ?? new SpawnState { Spawn = spawn.Name, Location = near };
        if (!Spawns.Contains(state)) Spawns.Add(state);
        var counter = Rolls.FirstOrDefault(r => r.Roll == spawn.Name);
        if (counter is null) Rolls.Add(counter = new RollCount { Roll = spawn.Name });
        var rand = new FastRand(Seed ^ ContentRuntimeModel.StableHash(spawn.Name), (ulong)counter.Count++);
        var before = ShipIds(sim).ToHashSet();
        var root = spawn.Required.Anchor == Anchor.Fleet
            ? (SimQueries.NearestHumanShip(sim, near) ?? throw new InvalidOperationException($"{Content}: no human ship for the spawn {spawn.Name}")).DetWorldCenter
            : near;
        try { ContentRuntime.Generator(spawn).Generate(sim, rand, loadInstantly: true, rootLoc: root); }
        finally
        {
            var spawned = ShipIds(sim).Where(id => !before.Contains(id)).Order().ToList();
            state.Ships.AddRange(spawned.Select(id => new ObjectiveTargetShip(sim.RequireGame(), sim.NodeId(), id)));
            Log.Info($"content mission {Content}: spawned {spawn.Name}, {spawned.Count} ships");
            ContentTelemetry.Spawn(this, spawn.Name, spawned.Count);
        }
        if (state.Ships.Count == 0) throw new InvalidOperationException($"the spawn {spawn.Name} made no ships");
    }

    /// <summary>Every ship of the system: live ships and ships in stasis (a spawn far from the players starts in stasis).</summary>
    static IEnumerable<ObjectID> ShipIds(SimRoot sim) =>
        Enumerable.Range(0, sim.Ships.Count).Select(i => sim.Ships[i].UniqueID).Concat(sim.Stasis.Select(s => s.ReservedObjectID));

    static void RemoveMarker(SimRoot sim, SpawnState place)
    {
        if (place.Marker is { } id && sim.Doodads[id] is POIDoodad poi) sim.Doodads.Remove(poi, dispose: true);
    }

    void OnSwitchedSimulation(object? sender, EventArgs e)
    {
        if (Mission is null || Completion != CompletionState.InProgress || Mission.Game.CurrentMapNode.UniqueID.Equals(NodeId)) return;
        switch (CurrentStep?.LeavePolicy)
        {
            case Leave.EndWithoutPay: FinishWithoutPay(); break;
            case Leave.Fail: FailMission("left"); break;
            case Leave.Skip:
                Log.Info($"content mission {Content}: step {Steps[StepIndex].Name} skipped, the players left");
                ContentTelemetry.Step(this, Steps[StepIndex].Name, "skipped");
                StepIndex++;
                OnDisplayLinesChanged();
                // The players are away, so the tick does not run: when no started step is left, the track ends now.
                if (Steps.Skip(StepIndex).All(s => IsThen(s) && !Started.Contains(s.Name))) CompleteWithPay();
                break;
        }
    }

    /// <summary>
    /// Completes with the pay that fired (spec 2627). Rewards of pay effects that never fired go away first. Without a CollectPay step the
    /// pay is given here, at the site: this objective's completion then ends the mission, and vanilla Complete() skips the rewards of an
    /// objective whose mission has ended, so the pay goes first.
    /// </summary>
    void CompleteWithPay()
    {
        var rewards = Rewards?.ToList() ?? [];
        for (int i = 0; i < rewards.Count; i++)
            if (!PayFired.Contains(RewardEffects.ElementAtOrDefault(i))) RemoveReward(rewards[i]);
        if (Plan is { PaysAtStation: true } || Mission is null)
        {
            Complete();
            ContentTelemetry.End(this, "completed", "");
            return;
        }
        foreach (var reward in Rewards ?? []) reward.GiveReward(Mission.Game);
        Finish();
        ContentTelemetry.End(this, "completed", "");
    }

    /// <summary>
    /// Spec 2633: End(Success) ends every content track of the mission, this one last: with the pay that fired, or without any pay.
    /// The vanilla objectives stay (the checks allow End(Success) only where they are CollectPay or none).
    /// </summary>
    void EndAllTracks(bool pay)
    {
        var all = new List<Objective>();
        foreach (var o in Mission?.Objectives ?? []) o.GetObjectives(all);
        foreach (var other in all.OfType<ContentObjective>().Where(o => o != this && o.Content == Content && o.Completion == CompletionState.InProgress))
            if (pay) other.CompleteWithPay(); else other.FinishWithoutPay();
        if (pay) CompleteWithPay(); else FinishWithoutPay();
    }

    void FailMission(string why)
    {
        Fail();
        ContentTelemetry.End(this, "failed", why);
    }

    void FinishWithoutPay()
    {
        Finish();
        ContentTelemetry.End(this, "no_pay", "");
    }

    /// <summary>Completes without giving any reward. Objective.Complete() always gives them.</summary>
    void Finish()
    {
        IsActive = false;
        Completion = CompletionState.Completed;
        OnDisplayLinesChanged();
    }

    static void Say(GameRoot game, string line) =>
        Run.OnNextFrame(() => UxKit.Guard("content line", () => { game.Gui.ShowAreaName(line); UxKit.ChatLine(game, line); }));
}
