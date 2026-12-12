using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Content.Escorts;
using HotCargo.Core;
using HotCargo.Missions;
using HotCargo.Missions.Mechanics;

namespace HotCargo.Content;

/// <summary>
/// Spec 137, 1862 to 1865: the runtime of <see cref="MineStep"/> (Claim Jumpers, Mining Escort). The miner works with vanilla systems:
/// salvage orders for its mining laser and collect orders for loose ore (<see cref="MinerWork"/>). Its AI has no strategy modules, so the
/// orders stand. The miner spawns with an empty hold, so all ore of the field's ore in its hold counts.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoMine")]
internal sealed class MineRun : StepRun<MineStep>
{
    /// <summary>Spec 1861: the ore to mine. 0 until the miner is first live.</summary>
    [Serialize(Optional = true)] public int Goal;
    /// <summary>The ore of the field's ore in the hold at the last work step.</summary>
    [Serialize(Optional = true)] public int Mined;
    /// <summary>The field has no rock with the ore left: the ore that is in counts as the goal.</summary>
    [Serialize(Optional = true)] public bool Dry;
    /// <summary>A player ship guarded the miner in the last tick. The share counts only while it does.</summary>
    [Serialize(Optional = true)] public bool Guarded;
    /// <summary>Game seconds until the next work step.</summary>
    [Serialize(Optional = true)] public double StepIn;
    /// <summary>Spec 141: the players left early; the pay is settled, and the step completes in its next tick.</summary>
    [Serialize(Optional = true)] public bool LeftEarly;
    /// <summary>Spec 1881 to 1886: the state of the escort guard rule (<see cref="MineGuard.Escort"/> only).</summary>
    [Serialize(Optional = true)] public EscortGuardState GuardState = new();

    /// <summary>The hold-still slack of a miner alone (the old Mining Escort MeetSlack).</summary>
    const float HoldSlack = 150f;

    ObjectiveTargetShip Miner(StepContext c) => MeetRun.ShipOf(c, Def(c).Miner);

    (Circle Area, ID<ResourceRules> Ore) Field(StepContext c) => ContentMining.FieldOf(c.Mission.SpawnOf(Def(c).Field));

    bool OreIn => Goal > 0 && (Mined >= Goal || Dry);

    internal override void Start(StepContext c)
    {
        if (Def(c).Guard is not EscortMineGuard escort) return;
        GuardState.LostSeconds = EscortGuard.CheckLostSeconds(c.Sim, escort.LostSeconds(c.T));
        GuardState.RaidAllegiance = c.Mission.Raiders(c.Sim);
    }

    internal override Vector2? Tick(StepContext c)
    {
        var d = Def(c);
        if (d.Gone(c.Mission, c.Game) is { } why)
        {
            Log.Info($"content mine {c.Step.Name}: {why}");
            c.Mission.Fail(c.Game, why, null, targetLost: true);
            return null;
        }
        var target = Miner(c);
        var (area, ore) = Field(c);
        // Spec 1881 to 1883: the escort guard rule runs also in stasis, where only its clock can lose the miner. A player ship in the field
        // guards it too: it moves from rock to rock across the field.
        bool guarded = d.Guard is EscortMineGuard
            && EscortGuard.Tick(c.Sim, target, GuardState, c.Mission.Tier, GuardedRoleRun.RaiderTag, c.Track.Changed, () => c.Mission.Fail(c.Game, "taken", null, targetLost: true), area);
        if (c.Mission.Completion != CompletionState.InProgress) return null;
        if (LeftEarly) return target.DetLocation() ?? area.Center;
        // In stasis the miner does not move or mine, like every ship far from the players.
        if (target.TargetShip is not { } ship)
        {
            SetGuarded(c, false);
            return null;
        }
        if (Goal == 0)
        {
            int held = MinerWork.OreHeld(ship, ore), room = MinerWork.Room(ship, ore);
            Goal = MechanicsModel.OreGoal(room + held, d.Goal(c.T));
            Log.Info($"content mine {c.Step.Name}: {ship.Metadata.PlainShipName} mines {ore}, goal {Goal} (room {room}, held {held})");
            c.Track.Changed();
        }
        if (d.Guard is NearMineGuard near)
        {
            Circle hull = ship.DetWorldBoundingCircle;
            guarded = c.Sim.Ships.HumanPlayerSignificantShips.Any(s => MechanicsModel.Gap(s.DetWorldCenter.DistanceTo(hull.Center), 0f, hull.Radius) <= near.Radius(c.T));
        }
        SetGuarded(c, guarded);
        StepIn -= c.Dt;
        if (StepIn > 0) return null;
        StepIn = d.WorkSeconds(c.T);
        Count(c, ship, ore);
        // Spec 137, 1863: the ore is in once every wave came (the rows fire only while guarded) and, with Clear, its ships are dead.
        if (OreIn)
            return SharesFired(c) && (d.Clear is not { } clear || c.Mission.Spawn(clear) is not { } raiders || !raiders.Ships.Any(a => a.IsAlive))
                ? ship.DetWorldCenter : null;
        // Alone, the miner stops work: the waves follow the mined ore, so a miner that mined alone would send its waves where no player is.
        if (!guarded)
        {
            if (GuardState.HoldAt is { } hold) MinerWork.MoveTo(ship, hold, null, HoldSlack);
            return null;
        }
        if (!MinerWork.Step(c.Sim, ship, ore, area, d.CollectRadius(c.T)))
        {
            Dry = true;
            Log.Info($"content mine {c.Step.Name}: no rock with {ore} is left in the field at {Mined}/{Goal}");
            c.Track.Changed();
        }
        return null;
    }

    void SetGuarded(StepContext c, bool guarded)
    {
        if (Guarded == guarded) return;
        Guarded = guarded;
        c.Track.Changed();
    }

    void Count(StepContext c, Ship ship, ID<ResourceRules> ore)
    {
        int before = Mined;
        Mined = MinerWork.OreHeld(ship, ore);
        if (Mined != before) c.Track.Changed();
    }

    /// <summary>Every AtShare row of the step fired, or the field is dry and skips the rows that did not fire.</summary>
    bool SharesFired(StepContext c) =>
        Dry && !Def(c).DrySendsWaves || c.Def.Rows.Select((row, i) => row is not AtShareRow || i < Fired.Count && Fired[i] > 0).All(x => x);

    /// <summary>The share of the goal in the hold; the whole goal when the field is dry.</summary>
    float OreShare => Dry ? 1f : MechanicsModel.OreShare(Mined, Goal);

    /// <summary>The share for the AtShare rows: a dry field reaches the whole goal only when it sends the waves that are left.</summary>
    internal override float? Share(StepContext c) => Guarded && Goal > 0 ? Dry && !Def(c).DrySendsWaves ? MechanicsModel.OreShare(Mined, Goal) : OreShare : null;

    /// <summary>The waves come around the miner.</summary>
    internal override EffectPlace TriggerPlace(StepContext c) => new(Where(c) ?? throw new InvalidOperationException($"{c.Step.Name}: the miner has no place"));

    internal override ObjectiveTargetShip? StepShip(StepContext c) => Miner(c);

    /// <summary>Spec 1893: with the escort guard rule, the miner is an escort that raiders want.</summary>
    internal override ObjectiveTargetShip? EscortShip(StepContext c) => Def(c).Guard is EscortMineGuard ? Miner(c) : null;

    internal override EscortGuardState? Guard => GuardState.LostSeconds > 0 ? GuardState : null;

    internal override IEnumerable<ObjectID> Markers => GuardState.MarkerId is { } id ? [id] : [];

    internal override bool Guards(StepContext c) => true;

    internal override Vector2? Where(StepContext c) => Miner(c).DetLocation() ?? c.Mission.SpawnOf(Def(c).Miner).Location;

    /// <summary>Spec 2293: the miner and its guard radius, or the field for the escort guard rule.</summary>
    internal override Circle? Area(StepContext c) => Def(c).Guard is NearMineGuard near && Miner(c).DetLocation() is { } at ? new Circle(at, near.Radius(c.T)) : Field(c).Area;

    internal override FocusTarget? Focus(StepContext c) => DeliverRun.FocusOn(c, Miner(c));

    internal override void Lines(StepContext c, List<Objective.DisplayLine> lines)
    {
        var d = Def(c);
        bool clearing = OreIn && d.Clearing is not null && d.Clear is { } clear && c.Mission.Spawn(clear) is { } raiders && raiders.Ships.Any(a => a.IsAlive);
        c.Mission.AddLine(c, lines, clearing ? d.Clearing : c.Def.LineText, CompletionState.InProgress);
        if (d.Guard is NearMineGuard && !Guarded && !OreIn) c.Mission.AddLine(c, lines, d.Waits, CompletionState.InProgress);
        if (EscortGuard.AloneLine(GuardState, Miner(c).GetXmlTargetName(c.Game.Sim), c.Game) is { } alone) lines.Add(alone);
        if (d.LeaveEarly && LeaveEarly.Line(c.Track, c.Game) is { } leave) lines.Add(leave);
    }

    internal override string? Fill(StepContext c, Token token) => token.Key switch
    {
        TokenKey.Mined => Whole(Mined),
        TokenKey.Goal => Goal > 0 ? Whole(Goal) : "?",
        _ => null,
    };

    /// <summary>Spec 141: the share of the goal in the hold, once the first AtShare row fired.</summary>
    internal override float Earned(StepContext c) => Def(c).LeaveEarly && !LeftEarly && Goal > 0 && Fired.Any(f => f > 0) ? OreShare : 0f;

    /// <summary>Spec 141: the confirmed leave (LeaveEarlyInput), on every machine. It settles the pay share; the next tick ends the step.</summary>
    internal override void Leave(StepContext c, int playerIndex)
    {
        float earned = Earned(c);
        if (earned <= 0f || c.Mission.Mission is not { } m)
        {
            Log.Info($"content mine {c.Step.Name}: leave from player {playerIndex} does not apply now");
            return;
        }
        Log.Info($"content mine {c.Step.Name}: player {playerIndex} left early with {Mined}/{Goal} ore, keeping {earned:0.000} of the pay");
        SettlePay(c, earned);
        LeftEarly = true;
        c.Track.Changed();
    }

    /// <summary>Tests (ms_step): the field runs dry, so the step completes once its rows fired and its raiders are dead.</summary>
    internal override void Finish(StepContext c)
    {
        Dry = true;
        c.Track.Changed();
    }

    internal override double? Measure(StepContext c, string name) => name switch
    {
        "ore" => Mined,
        "goal" => Goal,
        "guarded" => Guarded ? 1 : 0,
        "dry" => Dry ? 1 : 0,
        "earned" => Earned(c),
        "left_early" => LeftEarly ? 1 : 0,
        "salvage" => Miner(c).TargetShip?.Resources.GetSalvageJobs(Cosmoteer.Game.Multiplayer.MPValueType.Confirmed).Count() ?? -1,
        // Spec 1862: 1 when the live miner's next rock is in its field and out of the heat, 0 when it is not, -1 when it has no rock.
        "rock_in_field" => Miner(c).TargetShip is not { } ship ? throw new InvalidOperationException($"{c.Step.Name}: the miner is not live")
            : Field(c) is var (area, ore) && MinerWork.Rock(ship, ore, area) is { } rock ? (MinerWork.Workable(c.Sim, area)(rock) ? 1 : 0) : -1,
        _ => DeliverRun.ShipMeasure(c, Miner(c), name),
    };
}
