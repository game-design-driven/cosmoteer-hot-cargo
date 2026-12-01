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
/// Spec 2630, 2633: the one objective of a content mission. It derives from vanilla Sequential: its children are the objective tree of
/// the steps (spec 2633), where vanilla has the step a vanilla objective, and a run of content steps a <see cref="ContentSteps"/>. This
/// objective holds all state of the mission (the roll seed and counts, the spawns, the started steps, the pay) and runs the content
/// steps. It saves the content ID and the state, never the definition (spec 2672).
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoContent")]
internal sealed class ContentObjective : SequentialObjective, Missions.IMissionMarkers
{
    [ReflectiveSerialization(Explicit = true)]
    [SerialDerivedType(TypeName = "HotCargoContent")]
    [TrackMultipleReferences]
    [ReflectivePortableHashing(Explicit = true)]
    public sealed class Spawner : SequentialObjective.Spawner
    {
        /// <summary>The full content ID of the mission.</summary>
        [Serialize, PortableHash] public string Content = "";

        public override Objective? CreateObjectiveImpl(SimRoot sim, VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, out bool invalid)
        {
            var plan = ContentRuntime.Plan(Content);
            var game = sim.RequireGame();
            double now = Run.Current is { } run && run.Game == game ? run.State.GameSeconds : 0;
            ulong seed = rand.UInt64();
            var children = CreateSubObjectives(sim, mission, rand, objects, loc, out invalid);
            if (invalid) return null;
            var objective = new ContentObjective(Content, plan.Hash, sim.NodeId(), children) { Seed = seed, OfferedAt = now };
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
                objective.Spawns.Add(state);
            }
            int tier = Math.Max(1, ((CareerSimModeManager)sim.Mode).TierFields.GetTier(objective.Spawns.Count > 0 ? objective.Spawns[0].Location : loc));
            var t = ContentRuntime.TunablesFor(game);
            for (int i = 0; i < plan.Pays.Count; i++)
                foreach (var pay in plan.Pays[i].Effect.Pay)
                    if (ContentRuntime.CreateReward(pay, mission, rand, objects, loc, tier, t) is { } reward)
                    {
                        objective.AddReward(reward);
                        objective.RewardEffects.Add(i);
                    }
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
    /// <summary>Run game seconds at the offer: the start of a growing chance (spec 2635).</summary>
    [Serialize] double OfferedAt { get; set; }
    /// <summary>Full IDs of the steps that an outcome started (Outcomes.Then).</summary>
    [Serialize(Optional = true)] List<string> Started { get; set; } = [];
    [Serialize(Optional = true)] internal List<SpawnState> Spawns { get; private set; } = [];
    [Serialize(Optional = true)] List<RollCount> Rolls { get; set; } = [];
    /// <summary>For each reward of this objective, in order, the index of the pay effect that adds it (<see cref="ContentRuntime.MissionPlan.Pays"/>).</summary>
    [Serialize(Optional = true)] public List<int> RewardEffects { get; private set; } = [];
    /// <summary>The pay effects that fired.</summary>
    [Serialize(Optional = true)] public List<int> PayFired { get; private set; } = [];
    /// <summary>The pay effects that paid: a track pays its fired pay effects when it ends (spec 2627).</summary>
    [Serialize(Optional = true)] List<int> PayGiven { get; set; } = [];

    public override string ScriptTypeName => "HotCargoContent";

    IEnumerable<ObjectID> Missions.IMissionMarkers.MarkerIds => Spawns.Where(s => s.Marker is not null).Select(s => s.Marker!.Value);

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
    ContentRuntime.MissionPlan? Plan => ContentRuntime.TryPlan(Content) is { } p && p.Hash == DefinitionHash ? p : null;

    /// <summary>The steps of a track; empty when the content is gone or changed.</summary>
    internal IReadOnlyList<Step> StepsOf(ContentSteps track) => Plan is { } p ? p.Tree.Tracks[track.Track] : [];

    internal StepDef? CurrentStep(ContentSteps track) => track.StepIndex < StepsOf(track).Count ? StepsOf(track)[track.StepIndex].Definition : null;

    /// <summary>The tracks that run now: vanilla registered them (their turn in the tree came), and they have not ended.</summary>
    /// <summary>True when the mission ended, or an End effect ended every track: no later effect runs.</summary>
    bool Ended => Completion != CompletionState.InProgress || _tracks.All(t => t.Completion != CompletionState.InProgress);

    IEnumerable<ContentSteps> Running => _tracks.Where(t => t.Mission is not null && t.Completion == CompletionState.InProgress);

    /// <summary>Tests: the first running track, else the last track that ran.</summary>
    internal ContentSteps CurrentTrack => Running.FirstOrDefault() ?? _tracks.LastOrDefault(t => t.StepIndex > 0) ?? _tracks.FirstOrDefault()
        ?? throw new InvalidOperationException($"{Content}: the mission has no content steps");

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        // Spec 2672: every saved value of this objective (base Sequential hashes the children), so a new field can never be missing here.
        ContentIntegrity.Add(iHash, this);
    }

    public override int GetTypeIntegrityHash() => 0x4843_434E; // "HCCN"

    /// <summary>
    /// Spec 1972, 2293: the area of the running step for the mission's shared map ring. A reach: its place (a ship place moves with its
    /// ship), with the reach radius; the place's own marker covers it, so no second ring shows. A content defeat: the middle of the live
    /// ships, so the map shows the fight.
    /// </summary>
    internal Circle? AreaOf(ContentSteps track, GameRoot game)
    {
        if (track.Completion != CompletionState.InProgress || game.Sim?.MapNode?.UniqueID != NodeId) return null;
        switch (CurrentStep(track))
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

    internal bool IsShipAssociated(ContentSteps track, MetaShip ship) =>
        track.Completion == CompletionState.InProgress && CurrentStep(track) is DefeatStep d && Spawn(d.Target)?.Ships.Any(a => a.TargetMetaShip == ship) == true;

    public override bool IsPOIAssociated(POIDoodad poi) =>
        base.IsPOIAssociated(poi) || Completion == CompletionState.InProgress && Spawns.Any(s => s.Marker == poi.UniqueID);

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

    /// <summary>The line of a track: its running step, or the last step that ran. A hidden step that no outcome started never shows.</summary>
    internal void LinesOf(ContentSteps track, List<DisplayLine> lines, GameRoot game)
    {
        var steps = StepsOf(track);
        int index = Math.Min(track.StepIndex, steps.Count - 1);
        while (index >= 0 && IsThen(steps[index]) && !Started.Contains(steps[index].Name)) index--;
        if (index < 0) return;
        if (steps[index].Definition?.LineText is not { } text) return;
        // Live text: a growing chance or a count changes while the offer or the log shows it.
        lines.Add(new DisplayLine { Text = new LiveText(() => text.Render(t => Fill(t, game))), State = track.Completion });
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

    /// <summary>Spec 38: the risk chance of a mission now, from its risk roll. Null: no risk roll, or no content mission.</summary>
    internal static float? RiskOf(VanillaMission m)
    {
        var all = new List<ContentObjective>();
        foreach (var o in m.Objectives) o.GetObjectives(all);
        return all.FirstOrDefault() is { Plan.Definition.Risk: { } risk } content ? content.ChanceNow(risk, m.Game) : null;
    }

    SpawnState? Spawn(Spawn spawn) => Spawns.FirstOrDefault(s => s.Spawn == spawn.Name);

    EventHandler<SimRoot>? _tick;
    EventHandler<EventArgs>? _switched;

    public override void RegisterEvents(GameRoot game, bool isLoading)
    {
        game.EventHub.Tick += _tick ??= Errors.Guarded<SimRoot>("content mission tick", OnTick);
        game.SwitchedSimulation += _switched ??= Errors.Guarded<EventArgs>("content mission system switch", OnSwitchedSimulation);
        // Vanilla Sequential registers the children whose turn came.
        base.RegisterEvents(game, isLoading);
        if (Plan is null && Completion == CompletionState.InProgress)
        {
            Log.Info($"content mission {Content}: its content is gone or changed since it started, so it fails (spec 2672)");
            FailMission("content changed");
        }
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
        foreach (var track in Running.ToList()) RefreshLiveLines(track, sim.RequireGame());
        if (!sim.NodeId().Equals(NodeId)) return;
        // Tree order. A track that ends can start the next child of the tree; that one runs from the next tick.
        foreach (var track in Running.ToList()) RunTrack(sim, track);
    }

    void RunTrack(SimRoot sim, ContentSteps track)
    {
        var steps = StepsOf(track);
        while (track.Completion == CompletionState.InProgress && Completion == CompletionState.InProgress && track.StepIndex < steps.Count)
        {
            var step = steps[track.StepIndex];
            var def = step.Required;
            if (IsThen(step) && !Started.Contains(step.Name))
            {
                track.StepIndex++;
                continue;
            }
            if (Done(sim, def) is not { } at) return;
            Log.Info($"content mission {Content}: step {step.Name} done");
            ContentTelemetry.Step(this, track.Track, step.Name, "done");
            // The step is done before its effects run, so an effect that throws never runs twice.
            track.StepIndex++;
            track.Changed();
            Apply(sim, def.OnEndEffects, at);
        }
        if (track.Completion == CompletionState.InProgress && Completion == CompletionState.InProgress) EndTrack(track, pay: true);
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
        track.End();
    }

    /// <summary>Tests (ms_state): Completed when every track ended (a CollectPay can still wait), Failed when the mission failed.</summary>
    internal CompletionState StepsState => Completion == CompletionState.Failed ? CompletionState.Failed : Ended ? CompletionState.Completed : CompletionState.InProgress;

    void RefreshLiveLines(ContentSteps track, GameRoot game)
    {
        if (CurrentStep(track)?.LineText is not { } text) return;
        int percent = text.Tokens.Where(t => t.Subject is Roll).Sum(t => ContentRuntimeModel.Percent(ChanceNow((Roll)t.Subject!, game)));
        if (percent == track.ShownPercent) return;
        track.ShownPercent = percent;
        track.Changed();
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
        CurrentStep(CurrentTrack)?.LineText?.Tokens.FirstOrDefault(t => t.Subject is Roll) is { Subject: Roll roll } ? ContentRuntimeModel.Percent(ChanceNow(roll, game)) : -1;

    /// <summary>Tests: the offer becomes older by this many game seconds (a growing chance rises).</summary>
    internal void Age(double seconds) => OfferedAt -= seconds;

    /// <summary>Tests (ms_step): finishes the running step the way a player would. Single player.</summary>
    internal void TestStep(SimRoot sim)
    {
        switch (CurrentStep(CurrentTrack))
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
                    track.StepIndex++;
                    track.Changed();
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
        ContentTelemetry.End(this, _why == "no_pay" ? "no_pay" : "completed", "");
    }

    /// <summary>Vanilla Sequential calls this when a child fails; the content calls it through <see cref="FailMission"/>.</summary>
    public override void Fail()
    {
        base.Fail();
        ContentTelemetry.End(this, "failed", _why.Length > 0 ? _why : "objective");
    }

    void FailMission(string why)
    {
        _why = why;
        Fail();
    }

    static void Say(GameRoot game, string line) =>
        Run.OnNextFrame(() => UxKit.Guard("content line", () => { game.Gui.ShowAreaName(line); UxKit.ChatLine(game, line); }));
}
