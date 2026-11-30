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

        public override Objective? CreateObjectiveImpl(SimRoot sim, VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, out bool invalid)
        {
            var plan = ContentRuntime.Plan(Content);
            var game = sim.RequireGame();
            double now = Run.Current is { } run && run.Game == game ? run.State.GameSeconds : 0;
            var objective = new ContentObjective(Content, plan.Hash, sim.NodeId(), now, rand.UInt64());
            foreach (var spawn in plan.OfferSpawns)
            {
                // The latest object with the spawn's tag: the one that this offer group just spawned (vanilla SpawnedObjectSearch Latest).
                if (!objects.TryGetValue(new ID<SimObjectSpawner>(plan.Tag(spawn)), out var list) || list.Count == 0)
                {
                    invalid = true;
                    return null;
                }
                var found = list[^1];
                objective.Spawns.Add(new SpawnState { Spawn = spawn.Name, Location = found.Location.Center, Marker = found.UniqueID });
            }
            int tier = Math.Max(1, ((CareerSimModeManager)sim.Mode).TierFields.GetTier(objective.Spawns.Count > 0 ? objective.Spawns[0].Location : loc));
            var t = ContentRuntime.TunablesFor(game);
            for (int i = 0; i < plan.PayEffects.Count; i++)
                foreach (var pay in plan.PayEffects[i].Pay)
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
    /// <summary>Run game seconds at the offer: the start of a growing chance (spec 2635).</summary>
    [Serialize] public double OfferedAt { get; private set; }
    [Serialize] public ulong Seed { get; private set; }
    /// <summary>The index of the running step in the plan.</summary>
    [Serialize(Optional = true)] public int StepIndex { get; private set; }
    /// <summary>Full IDs of the hidden steps that an outcome started.</summary>
    [Serialize(Optional = true)] public List<string> Started { get; private set; } = [];
    [Serialize(Optional = true)] public List<SpawnState> Spawns { get; private set; } = [];
    [Serialize(Optional = true)] public List<RollCount> Rolls { get; private set; } = [];
    /// <summary>For each reward of this objective, in order, the index of the pay effect that adds it.</summary>
    [Serialize(Optional = true)] public List<int> RewardEffects { get; private set; } = [];
    /// <summary>The pay effects that fired.</summary>
    [Serialize(Optional = true)] public List<int> PayFired { get; private set; } = [];

    public override string ScriptTypeName => "HotCargoContent";

    IEnumerable<ObjectID> Missions.IMissionMarkers.MarkerIds => Spawns.Where(s => s.Marker is not null).Select(s => s.Marker!.Value);

    ContentObjective(string content, string hash, ObjectID nodeId, double offeredAt, ulong seed)
    {
        Content = content;
        DefinitionHash = hash;
        NodeId = nodeId;
        OfferedAt = offeredAt;
        Seed = seed;
    }

    [GenericConstructor]
    ContentObjective(GenericSerialReader reader) => reader.ReflectiveRead(this);

    /// <summary>The plan, or null when the content is gone or changed since this mission started (spec 2672).</summary>
    ContentRuntime.MissionPlan? Plan => ContentRuntime.TryPlan(Content) is { } p && p.Hash == DefinitionHash ? p : null;

    StepDef? CurrentStep => Plan is { } p && StepIndex < p.Steps.Count ? p.Steps[StepIndex].Definition : null;

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        StepIndex.GetIntegrityHash(iHash);
        Started.Count.GetIntegrityHash(iHash);
        PayFired.Count.GetIntegrityHash(iHash);
        foreach (var r in Rolls) r.Count.GetIntegrityHash(iHash);
        foreach (var s in Spawns) s.Ships.Count.GetIntegrityHash(iHash);
    }

    public override int GetTypeIntegrityHash() => 0x4843_434E; // "HCCN"

    public override Range<int>? GetTierRange(SimRoot curSim) => null;

    public override MapNode? GetFirstMapNode(GameRoot game) => game.Map.Nodes[NodeId];

    public override Circle? GetAreaLocation(GameRoot game) =>
        CurrentStep is ReachStep r && game.CurrentMapNode.UniqueID.Equals(NodeId) && Spawn(r.Place) is { } s ? new Circle(s.Location, r.Radius) : null;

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

    /// <summary>Spec 2627: pay that an outcome can still add shows; once a roll fired, only the pay that fired shows.</summary>
    public override void GetRewardDisplayLines(List<(ITextProvider Text, ITextProvider? Tooltip)> lines, GameRoot game, Dictionary<int, int>? implicitFame = null)
    {
        var rewards = Rewards ?? [];
        bool anyRoll = Rolls.Count > 0;
        for (int i = 0; i < rewards.Count; i++)
        {
            if (anyRoll && !PayFired.Contains(RewardEffects.ElementAtOrDefault(i))) continue;
            rewards[i].GetDisplayLines(lines, game, implicitFame);
            if (rewards[i] is FameReward fame) implicitFame?.Remove(fame.MaxFame);
        }
    }

    public override void GetDisplayLinesImpl(List<DisplayLine> lines, GameRoot game, CompletionState parentState)
    {
        if (Plan is not { } plan) return;
        int index = Math.Min(StepIndex, plan.Steps.Count - 1);
        if (index < 0) return;
        var def = plan.Steps[index].Definition;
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
        "crates" => Run.Current is { } run ? run.State.FleetTech.ToString(CultureInfo.InvariantCulture) : "",
        _ => throw new InvalidOperationException($"content token {token.Key} has no value here ({Content})"),
    };

    float ChanceNow(Roll roll, GameRoot game)
    {
        var t = ContentRuntime.TunablesFor(game);
        double now = Run.Current is { } run && run.Game == game ? run.State.GameSeconds : OfferedAt;
        return roll.Required.Chance switch
        {
            FixedChance f => Math.Clamp(f.Value(t), 0f, 1f),
            GrowingChance g => ContentRuntimeModel.Growing(now - OfferedAt, g.Start(t), g.PerMinute(t), g.Max(t)),
            var c => throw new InvalidOperationException($"unknown chance {c.GetType().Name}"),
        };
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
            Fail();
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
        RefreshLiveLines(sim.RequireGame(), plan);
        if (!sim.NodeId().Equals(NodeId)) return;
        while (Completion == CompletionState.InProgress && StepIndex < plan.Steps.Count)
        {
            var step = plan.Steps[StepIndex];
            var def = step.Required;
            if (def.IsHidden && !Started.Contains(step.Name))
            {
                StepIndex++;
                continue;
            }
            if (!Advance(sim, def)) return;
            Log.Info($"content mission {Content}: step {step.Name} done");
            StepIndex++;
            OnDisplayLinesChanged();
        }
        if (Completion == CompletionState.InProgress) CompleteWithPay();
    }

    void RefreshLiveLines(GameRoot game, ContentRuntime.MissionPlan plan)
    {
        if (CurrentStep?.LineText is not { } text) return;
        int percent = text.Tokens.Where(t => t.Subject is Roll).Sum(t => ContentRuntimeModel.Percent(ChanceNow((Roll)t.Subject!, game)));
        if (percent == _shown) return;
        _shown = percent;
        OnDisplayLinesChanged();
    }

    /// <summary>True when the step is done. A step may end the mission through an outcome.</summary>
    bool Advance(SimRoot sim, StepDef def)
    {
        switch (def)
        {
            case ReachStep reach:
            {
                if (Spawn(reach.Place) is not { } place) throw new InvalidOperationException($"{Content}: the place {reach.Place.Name} has no spawn state");
                // Limit: the distance is center to center, like the objectives it replaces. Hull distance comes with Measure (spec 2631).
                if (SimQueries.NearestHumanShip(sim, place.Location) is not { } ship || ship.DetWorldCenter.DistanceTo(place.Location) > reach.Radius) return false;
                RemoveMarker(sim, place);
                if (def.ArriveRoll is { } roll) RunRoll(sim, roll, ship.DetWorldCenter);
                return true;
            }
            case DefeatStep defeat:
                return Spawn(defeat.Target) is { } s && s.Ships.All(a => !a.IsAlive);
            default:
                throw new InvalidOperationException($"{Content}: the step kind {def.GetType().Name} has no runtime");
        }
    }

    /// <summary>Tests: the first chance token of the running step's line, as a whole percent; -1 when it has none.</summary>
    internal int FirstChancePercent(GameRoot game) =>
        CurrentStep?.LineText?.Tokens.FirstOrDefault(t => t.Subject is Roll) is { Subject: Roll roll } ? ContentRuntimeModel.Percent(ChanceNow(roll, game)) : -1;

    /// <summary>Tests: the offer becomes older by this many game seconds (a growing chance rises).</summary>
    internal void Age(double seconds) => OfferedAt -= seconds;

    /// <summary>Tests (ms_step): finishes the running step the way a player would. Single player.</summary>
    internal void TestStep(SimRoot sim)
    {
        switch (CurrentStep)
        {
            case ReachStep r:
                var place = Spawn(r.Place) ?? throw new InvalidOperationException($"{Content}: the place {r.Place.Name} has no spawn state");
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
        if (index < 0 || index >= side.Count) return;
        Apply(sim, side[index], near);
    }

    void Apply(SimRoot sim, RollOutcome outcome, Vector2 near)
    {
        var game = sim.RequireGame();
        if (outcome.Text is { } text) Say(game, text.Render(tok => Fill(tok, game)));
        var plan = Plan!;
        var t = ContentRuntime.TunablesFor(game);
        // The place of the effects: a loot hull moves the later effects beside it.
        var at = near;
        foreach (var effect in outcome.Do)
        {
            if (Completion != CompletionState.InProgress) return;
            switch (effect)
            {
                case EndEffect end when end.Result == Result.Fail: Fail(); break;
                case EndEffect { Pay: true }: CompleteWithPay(); break;
                case EndEffect: FinishWithoutPay(); break;
                case StartEffect start: if (!Started.Contains(start.Step.Name)) Started.Add(start.Step.Name); break;
                case PayEffect pay: PayFired.Add(plan.PayEffects.FindIndex(p => ReferenceEquals(p, pay))); break;
                case RollEffect re: RunRoll(sim, re.Roll, at); break;
                case LootEffect loot: at = SpawnLoot(sim, loot.Hulk, at); break;
                case TechCrateEffect tech:
                    int units = tech.Units(t);
                    if (units > 0) (ContentEffects.DropTech ?? throw new InvalidOperationException("the Tech area set no DropTech"))(sim, at, units);
                    Log.Info($"content mission {Content}: tech crate of {units}");
                    break;
                case SpawnEffect spawn: SpawnNow(sim, spawn.Spawn, at); break;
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

    void SpawnNow(SimRoot sim, Spawn spawn, Vector2 near)
    {
        var state = Spawn(spawn) ?? new SpawnState { Spawn = spawn.Name, Location = near };
        if (!Spawns.Contains(state)) Spawns.Add(state);
        var counter = Rolls.FirstOrDefault(r => r.Roll == spawn.Name);
        if (counter is null) Rolls.Add(counter = new RollCount { Roll = spawn.Name });
        var rand = new FastRand(Seed ^ ContentRuntimeModel.StableHash(spawn.Name), (ulong)counter.Count++);
        var before = ShipIds(sim).ToHashSet();
        ContentRuntime.Generator(spawn).Generate(sim, rand, loadInstantly: true, rootLoc: near);
        var spawned = ShipIds(sim).Where(id => !before.Contains(id)).Order().ToList();
        if (spawned.Count == 0) throw new InvalidOperationException($"{Content}: the spawn {spawn.Name} made no ships");
        state.Ships.AddRange(spawned.Select(id => new ObjectiveTargetShip(sim.RequireGame(), sim.NodeId(), id)));
        Log.Info($"content mission {Content}: spawned {spawn.Name}, {spawned.Count} ships");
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
            case Leave.Fail: Fail(); break;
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
            return;
        }
        foreach (var reward in Rewards ?? []) reward.GiveReward(Mission.Game);
        FinishWithoutPay();
    }

    /// <summary>Completes without giving any reward. Objective.Complete() always gives them.</summary>
    void FinishWithoutPay()
    {
        IsActive = false;
        Completion = CompletionState.Completed;
        OnDisplayLinesChanged();
    }

    static void Say(GameRoot game, string line) =>
        Run.OnNextFrame(() => UxKit.Guard("content line", () => { game.Gui.ShowAreaName(line); UxKit.ChatLine(game, line); }));
}
