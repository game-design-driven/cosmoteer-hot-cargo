using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.GalaxyMap;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling;
using Halfling.Geometry;
using Cosmoteer.Game.Multiplayer;
using Halfling.PortableHashing;
using Halfling.Random;
using Halfling.Serialization;
using Halfling.Serialization.Generic;
using HotCargo.Core;

namespace HotCargo.Missions.Mechanics;

/// <summary>
/// Rules type "HotCargoClaimJumpers" (spec 137): an Ore Tender works its claim in an asteroid field. It mines the field's ore only while
/// a ship of the players is near (GuardRadius), raider waves come at shares of the ore goal and go for the barge, and the job is done
/// when the goal is in the hold and every raider of the job is dead. The barge dies: the mission fails. The players can leave early
/// for the share of the ore that is in (spec 141). The barge spawns with the offer, at the edge of its field.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoClaimJumpers")]
internal sealed class ClaimJumpersObjective : Objective, ILeaveEarly, IGuardJob
{
    [ReflectiveSerialization(Explicit = true)]
    [SerialDerivedType(TypeName = "HotCargoClaimJumpers")]
    [TrackMultipleReferences]
    [ReflectivePortableHashing(Explicit = true)]
    public sealed class Spawner : ObjectiveSpawner
    {
        /// <summary>The spawn tag of asteroid field POIs. The barge takes the field nearest to the group's root that fits (MiningFields).</summary>
        [Serialize, PortableHash] public ID<SimObjectSpawner> FieldTag;
        /// <summary>The POI type of a mining field (vanilla ship graveyards carry the field tag too).</summary>
        [Serialize, PortableHash] public ID<DoodadRules> FieldPoi;
        /// <summary>The station whose faction owns the barge.</summary>
        [Serialize, PortableHash] public SpawnedObjectSearch StationTag = null!;
        [Serialize(Optional = true), PortableHash] public int TierOffset;

        public override Objective? CreateObjectiveImpl(SimRoot sim, Mission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, out bool invalid)
        {
            invalid = !objects.TryFindObject(StationTag, loc, rand, out var station);
            if (invalid) return null;
            ObjectID stationId = station!.UniqueID ?? throw new InvalidOperationException($"station tag {StationTag} found an object without an ID");
            if (MinerShip.StationFaction(sim, stationId) is not { } faction)
            {
                Log.Info("claim jumpers offer dropped: the station has no faction");
                invalid = true;
                return null;
            }
            var fields = MiningFields.Fields(sim, objects, FieldTag, FieldPoi, loc, out _);
            if (MiningFields.Pick(sim, fields, MiningFields.OwnShipTags(sim, FieldPoi)) is not { } picked)
            {
                Log.Info($"claim jumpers offer dropped: none of {fields.Count} asteroid fields has ore, no hostile ship and no sun heat");
                invalid = true;
                return null;
            }
            var (area, ore) = picked;
            var t = MechanicsArea.TunablesFor(sim.RequireGame()).ClaimJumpers;
            // At the field's edge on the station's side, on a spot that no ship, rock in stasis or sun heat blocks.
            Vector2 toStation = Vector2.FromAngle(area.Center.DirectionTo(station.Location.Center));
            var barge = MinerShip.Spawn(sim, rand, faction,
                radius => Dev.Autotest.ClearSpotNear(sim, area.Center + toStation * (area.Radius + t.EdgeGap + radius), 0f, radius),
                station.Location.Center.DirectionTo(area.Center));
            return new ClaimJumpersObjective(new ObjectiveTargetShip(sim.RequireGame(), barge), area, ore)
            {
                Tier = Math.Max(1, ((CareerSimModeManager)sim.Mode).TierFields.GetTier(area.Center) + TierOffset),
            };
        }
    }

    [Serialize] public ObjectiveTargetShip Barge { get; private set; }
    [Serialize] public Vector2 Field { get; private set; }
    [Serialize] public float FieldSize { get; private set; }
    [Serialize] public ID<ResourceRules> Ore { get; private set; }
    [Serialize(Optional = true)] public int Tier { get; private set; }
    /// <summary>The ore to mine. 0 until the barge is first live.</summary>
    [Serialize(Optional = true)] public int Goal { get; private set; }
    /// <summary>Ore that the barge held when the goal was set. Only ore above it counts.</summary>
    [Serialize(Optional = true)] public int BaseOre { get; private set; }
    /// <summary>Ore that counts now (the last sim count).</summary>
    [Serialize(Optional = true)] public int Mined { get; private set; }
    /// <summary>True when the field has no rock with the ore left: the ore that is in counts as the goal.</summary>
    [Serialize(Optional = true)] public bool Dry { get; private set; }
    /// <summary>Player index of all wave ships of this objective. 0 until the first wave.</summary>
    [Serialize(Optional = true)] public int WaveAllegiance { get; private set; }
    [Serialize(Optional = true)] public int WavesSent { get; private set; }
    /// <summary>Game seconds until the next work step.</summary>
    [Serialize(Optional = true)] public double StepIn { get; private set; }
    /// <summary>Fraction of the pay that the mission rewards were set to. Null until the objective completes.</summary>
    [Serialize(Optional = true)] public float? Settled { get; private set; }

    /// <summary>UI only: true when the last sim tick found a ship of the players near the barge.</summary>
    public bool Guarded { get; private set; }

    public static readonly ID<SimObjectSpawner> WaveTag = new("hc_claim_raider");

    public override string ScriptTypeName => "HotCargoClaimJumpers";

    public float PayFactor => 1f;

    public ClaimJumpersObjective(ObjectiveTargetShip barge, Circle field, ID<ResourceRules> ore)
    {
        Barge = barge ?? throw new ArgumentNullException(nameof(barge));
        if (!(field.Radius > 0f)) throw new ArgumentOutOfRangeException(nameof(field), field, "a field needs a radius above 0");
        Field = field.Center;
        FieldSize = field.Radius;
        Ore = ore;
    }

    [GenericConstructor]
    ClaimJumpersObjective(GenericSerialReader reader)
    {
        Barge = null!;
        reader.ReflectiveRead(this);
    }

    static ClaimJumpersTunables Settings(GameRoot game) => MechanicsArea.TunablesFor(game).ClaimJumpers;

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        Barge.GetIntegrityHash(iHash);
        Goal.GetIntegrityHash(iHash);
        Mined.GetIntegrityHash(iHash);
        WavesSent.GetIntegrityHash(iHash);
        Dry.GetIntegrityHash(iHash);
    }

    public override Range<int>? GetTierRange(SimRoot curSim) => Tier;

    public override MapNode? GetFirstMapNode(GameRoot game) => Barge.MapNode;

    /// <summary>Spec 2293: the barge and the guard radius around it. The shared map ring follows it.</summary>
    public override Circle? GetAreaLocation(GameRoot game) =>
        Completion == CompletionState.InProgress && game.Sim?.MapNode?.UniqueID == Barge.MapNodeID && Barge.DetLocation() is { } at
            ? new Circle(at, Settings(game).GuardRadius) : null;

    public override bool IsShipAssociated(MetaShip ship) => Completion == CompletionState.InProgress && Barge.TargetMetaShip == ship;

    public override bool CheckExpired(GameRoot game) => Completion == CompletionState.Failed || !Barge.IsAlive;

    ResourceRules OreRules => Ore.GetResourceRules();

    public override void GetStringArgs(Dictionary<string, object?> args, GameRoot game)
    {
        base.GetStringArgs(args, game);
        args["target_ship"] = Barge.GetXmlTargetName(game.Sim);
        args["resource_type_plural"] = OreRules.PluralNameKey ?? OreRules.NameKey;
        args["resource_icon"] = OreRules.TextIconXml;
        args["wave_count"] = Settings(game).WaveShares.Length;
    }

    /// <summary>Spec 2292: the vanilla target focus, else the barge's place (also in stasis, not yet discovered).</summary>
    public override bool CanFocusDisplayLine(GameRoot game) => MissionFocus.CanFocus(game, Barge);

    public override void OnDisplayLineFocused(GameRoot game) => MissionFocus.Focus(game, Barge);

    /// <summary>The goal is in the hold, or the field ran dry.</summary>
    bool OreIn => Goal > 0 && (Mined >= Goal || Dry);

    int LiveRaiders(SimRoot sim) => WaveAllegiance == 0 ? 0 : SimQueries.TaggedShips(sim, WaveTag).Count(s => s.PlayerIndex == WaveAllegiance);

    /// <summary>Spec 141: the share of the goal in the hold, once the first wave came.</summary>
    public float EarnedFraction(GameRoot game) =>
        Completion != CompletionState.InProgress || WavesSent == 0 || Goal <= 0 ? 0f : Dry ? 1f : MechanicsModel.OreShare(Mined, Goal);

    public override void GetDisplayLinesImpl(List<DisplayLine> lines, GameRoot game, CompletionState parentState)
    {
        string name = Barge.GetXmlTargetName(game.Sim);
        string ore = OreRules.TextIconXml + " " + OreRules.GetPluralName();
        string goal = Goal > 0 ? Goal.ToString() : Strings.GetText("HotCargoMechanics/MiningGoalPending");
        var text = OreIn && Completion == CompletionState.InProgress && game.Sim is { } sim
            ? Strings.KeyStringFmt("HotCargoMechanics/ClaimClearFmt", name, LiveRaiders(sim))
            : Strings.KeyStringFmt("HotCargoMechanics/ClaimFmt", name, ore, Mined, goal);
        lines.Add(new DisplayLine { Text = text, State = Completion, CanFocus = CanFocusDisplayLine, OnFocused = OnDisplayLineFocused });
        if (Completion != CompletionState.InProgress) return;
        if (!Guarded && !OreIn) lines.Add(new DisplayLine { Text = Strings.KeyStringFmt("HotCargoMechanics/ClaimWaitsFmt", name), State = CompletionState.InProgress });
        if (LeaveEarly.Line(this, game) is { } leave) lines.Add(leave);
    }

    bool _shownGuarded;
    int _shownRaiders = -1;

    public override void RefreshDisplayLines(GameRoot game)
    {
        int raiders = game.Sim is { } sim ? LiveRaiders(sim) : 0;
        if (Guarded == _shownGuarded && raiders == _shownRaiders) return;
        _shownGuarded = Guarded;
        _shownRaiders = raiders;
        OnDisplayLinesChanged();
    }

    EventHandler<SimRoot>? _tick;
    EventHandler<EventArgs>? _bargeKilled;

    public override void RegisterEvents(GameRoot game, bool isLoading)
    {
        Barge.Killed += _bargeKilled ??= Errors.Guarded<EventArgs>("claim jumpers barge killed", OnBargeKilled);
        game.EventHub.Tick += _tick ??= Errors.Guarded<SimRoot>("claim jumpers tick", OnTick);
        if (!isLoading && !Barge.IsAlive) OnBargeKilled(null, EventArgs.Empty);
    }

    public override void UnregisterEvents(GameRoot game)
    {
        Barge.Killed -= _bargeKilled;
        game.EventHub.Tick -= _tick;
    }

    void OnBargeKilled(object? sender, EventArgs e)
    {
        if (Completion != CompletionState.InProgress) return;
        Log.Info($"claim jumpers failed: the barge died with {Mined}/{Goal} ore");
        Fail();
    }

    void OnTick(object? sender, SimRoot sim)
    {
        if (Mission is null || Completion != CompletionState.InProgress || sim != Mission.Game.Sim || sim.NodeId() != Barge.MapNodeID) return;
        Guarded = false;
        // In stasis the barge does not move or mine, like every ship far from the players.
        if (Barge.TargetShip is not { } ship) return;
        var t = Settings(sim.RequireGame());
        if (Goal == 0)
        {
            BaseOre = MinerWork.OreHeld(ship, Ore);
            Goal = MechanicsModel.OreGoal(Autonomy.AutonomyWorld.CargoRoom(ship, Ore), t.OreGoal);
            Log.Info($"claim jumpers: {ship.Metadata.PlainShipName} mines {Ore}, goal {Goal} (room {Autonomy.AutonomyWorld.CargoRoom(ship, Ore)}, held {BaseOre})");
            OnDisplayLinesChanged();
        }
        Circle hull = ship.DetWorldBoundingCircle;
        Guarded = sim.Ships.HumanPlayerSignificantShips.Any(s => MechanicsModel.Gap(s.DetWorldCenter.DistanceTo(hull.Center), 0f, hull.Radius) <= t.GuardRadius);
        StepIn -= sim.FixedUpdater.Interval.Seconds;
        if (StepIn > 0) return;
        StepIn = t.StepSeconds;
        Count(ship);
        WaveSpawns.Follow(sim, WaveTag, WaveAllegiance, ship.DetWorldCenter);
        // Alone, the barge stops work and no wave comes: a wave where no player is would only kill the barge. Once the ore is in, the
        // waves that are left come at once, so neither a fast field nor dropped ore skips the fight.
        if (Guarded)
        {
            int due = (OreIn ? t.WaveShares.Length : MechanicsModel.WavesReached(Mined, Goal, t.WaveShares)) - WavesSent;
            // A wave that fails (no ship with the tags) rests on its own, and the mining goes on.
            for (int i = 0; i < due; i++) Errors.Guard("claim jumpers wave", () => SpawnWave(sim, ship, t));
        }
        if (OreIn)
        {
            if (WavesSent < t.WaveShares.Length || LiveRaiders(sim) > 0) return;
            Log.Info($"claim jumpers: claim held with {Mined}/{Goal} ore{(Dry ? " (field dry)" : "")}, {WavesSent} waves");
            Settle(1f);
            Complete();
            return;
        }
        if (!Guarded) return;
        if (!MinerWork.Step(sim, ship, Ore, new Circle(Field, FieldSize), t.CollectRadius))
        {
            Dry = true;
            Log.Info($"claim jumpers: no rock with {Ore} is left in the field at {Mined}/{Goal}");
            OnDisplayLinesChanged();
        }
    }

    /// <summary>The counted ore: what the barge holds above BaseOre.</summary>
    void Count(Ship ship)
    {
        int before = Mined;
        Mined = Math.Max(0, MinerWork.OreHeld(ship, Ore) - BaseOre);
        if (Mined != before) OnDisplayLinesChanged();
    }

    /// <summary>Spec 141: the confirmed leave (LeaveEarlyInput). Invalid on this machine's state: nothing happens.</summary>
    public void Leave(SimRoot sim, int playerIndex)
    {
        float earned = EarnedFraction(sim.RequireGame());
        if (Mission is null || earned <= 0f)
        {
            Log.Info($"claim jumpers: leave from player {playerIndex} does not apply now");
            return;
        }
        Log.Info($"claim jumpers: player {playerIndex} left early with {Mined}/{Goal} ore, keeping {earned:0.00} of the pay");
        Settle(earned);
        Complete();
        OnDisplayLinesChanged();
    }

    void Settle(float fraction)
    {
        if (Mission is null || Settled is not null) return;
        Settled = fraction;
        LeaveEarly.Settle(Mission, fraction, PayFactor);
    }

    /// <summary>One raider wave around the barge, from a random side. Sim tick only (sim.Rand). Internal for the autotest.</summary>
    internal void SpawnWave(SimRoot sim, Ship barge, ClaimJumpersTunables t)
    {
        var career = (CareerSimModeManager)sim.Mode;
        if (WaveAllegiance == 0) WaveAllegiance = career.AllocUniquePlayerIndex();
        int live = LiveRaiders(sim);
        // Spec 334: co-op scales the wave and the live cap.
        int wanted = Scaling.EnemyScale.FightCount(MechanicsModel.WaveShipCount(t.ShipsBase, t.ShipsPerTier, Tier, 0, int.MaxValue), sim);
        int count = Math.Clamp(wanted, 0, Math.Max(0, Scaling.EnemyScale.FightCap(t.MaxLiveShips, sim) - live));
        int shipTier = MechanicsModel.WaveShipTier(t.ShipTierBase, t.ShipTierPerTier, Tier, t.ShipTierMax);
        WavesSent++;
        WaveSpawns.Spawn(sim, barge.DetWorldCenter, sim.Rand.Direction(), count, shipTier, t.ShipTags, WaveAllegiance, WaveTag);
        Log.Info($"claim jumpers: wave {WavesSent} of {count} tier-{shipTier} ships at ore {Mined}/{Goal} ({live} still live)");
        OnDisplayLinesChanged();
    }

    /// <summary>
    /// The TargetFocus when the wave ship is a raider of a Claim Jumpers job in progress and the target is its barge, else 0. Read by the
    /// convoy raider rule (Missions/ConvoyTargetPatch.cs) in the AI target choice. Sim state only.
    /// </summary>
    internal static float FocusOn(Run run, Ship wave, Ship target)
    {
        if (!wave.HasTag(WaveTag)) return 0f;
        foreach (Mission m in run.Mode.Missions)
        {
            if (m.Completion != CompletionState.InProgress) continue;
            var found = new List<ClaimJumpersObjective>();
            m.GetObjectives(found);
            foreach (var o in found)
                if (o.Completion == CompletionState.InProgress && o.WaveAllegiance != 0 && o.WaveAllegiance == wave.Metadata.PlayerIndex && o.Barge.ShipID == target.UniqueID)
                    return Settings(run.Game).TargetFocus;
        }
        return 0f;
    }

    public override int GetTypeIntegrityHash() => 0x4843_434A; // "HCCJ"
}
