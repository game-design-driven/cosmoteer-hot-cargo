using System.Globalization;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2630: the runtime of the running step of a track, with the state that the step needs (a clock, a held item). Its track saves it.
/// One subclass for each step kind; content never sees it. The content objective calls it in the order of spec 2636.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialBaseType(Explicit = true)]
internal abstract class StepRun
{
    /// <summary>Spec 2635: for each trigger row of the step, how often it fired. The content objective runs the rows.</summary>
    [Serialize(Optional = true)] public List<int> Fired = [];
    /// <summary>Spec 2637: the money factor that Boost orders added (the factor is 1 + this).</summary>
    [Serialize(Optional = true)] public float PayBonus;
    /// <summary>Spec 141, 2637: the mission's rewards are set to their share (a leave, or a done step with a pay factor). Once only.</summary>
    [Serialize(Optional = true)] public bool Settled;
    /// <summary>Spec 2637: a player clicked the Confirm order; the step completes in its next tick.</summary>
    [Serialize(Optional = true)] public bool Confirmed;

    /// <summary>Spec 2635: the clock of the step for Every rows (a Stay: the held time), or null for a step without a clock.</summary>
    internal virtual double? Clock(StepContext c) => null;

    /// <summary>Spec 2635: the share of the step for AtShare rows (a Deliver: the share of its route), or null while it does not count.</summary>
    internal virtual float? Share(StepContext c) => null;

    /// <summary>Spec 2635: where the effects of the step's trigger rows happen.</summary>
    internal virtual EffectPlace TriggerPlace(StepContext c) =>
        new(Where(c) ?? throw new InvalidOperationException($"{c.Step.Name}: the step has no place for its trigger rows"));

    /// <summary>Spec 1850 to 1855: the ship that the step escorts (a Meet, a Deliver with a guarded role), or null.</summary>
    internal virtual ObjectiveTargetShip? EscortShip(StepContext c) => null;

    /// <summary>Tests: where the step's ship goes now, or null.</summary>
    internal virtual Vector2? Way(StepContext c) => null;

    /// <summary>Spec 1850: the step's ship waits for the players' "Ready".</summary>
    internal virtual bool Waiting => false;

    /// <summary>Spec 1850: a player answered "Ready". Runs in the shared choice input, on every machine.</summary>
    internal virtual void Depart(StepContext c, int playerIndex) => throw new InvalidOperationException($"{c.Step.Name}: no ship waits");

    /// <summary>The guard state of a role with the guard rule (requirements 1881 to 1885), or null.</summary>
    internal virtual Missions.EscortGuardState? Guard => null;

    /// <summary>Tests (ms_m_&lt;name&gt;): a measure of the running step; "fired" counts its trigger rows, "pay_factor" and "confirmed" read its orders.</summary>
    internal double? MeasureOf(StepContext c, string name) => name switch
    {
        "fired" => Fired.Sum(),
        "pay_factor" => PayFactor(c),
        "confirmed" => Confirmed ? 1 : 0,
        _ => Measure(c, name),
    };

    /// <summary>Once, in the step's system, before the first tick.</summary>
    internal virtual void Start(StepContext c) { }

    /// <summary>
    /// C4: once, when the step stops running: done, skipped, or its track or mission ended. Default: its markers go (also in another system,
    /// at the next arrival there). A mission that leaves the log loses them through its track, which names them (IMissionMarkers).
    /// </summary>
    internal virtual void End(StepContext c, StepEnd why)
    {
        Missions.MissionMarkers.Drop(c.Game, c.Mission.NodeId, Markers);
        // Spec 2637: a done step with a pay factor pays the whole share with it, unless an early leave settled a share before.
        if (why == StepEnd.Done && PayBonus > 0f && !Settled) SettlePay(c, 1f);
    }

    /// <summary>
    /// Spec 141, 2637: sets the mission's money rewards to the share × the pay factor and its fame rewards to the share. Once only; the
    /// rewards pay later through ReceiveRewards.
    /// </summary>
    internal void SettlePay(StepContext c, float share)
    {
        if (Settled) throw new InvalidOperationException($"{c.Step.Name}: the pay is settled already");
        var m = c.Mission.Mission ?? throw new InvalidOperationException($"{c.Step.Name}: the pay settles outside a mission");
        Settled = true;
        Missions.Mechanics.LeaveEarly.Settle(m, share, PayFactor(c));
        Log.Info($"content step {c.Step.Name}: pay settled at {share:0.000} of the pay, money x{PayFactor(c):0.00}");
    }

    /// <summary>Spec 2637: the Confirm order can complete the step now: its own rule is met. Only a step kind with such a rule says yes.</summary>
    internal virtual bool Ready(StepContext c) => false;

    /// <summary>Spec 2637: the order of the row is enabled now.</summary>
    internal bool Enabled(StepContext c, OrderDef order) => order switch
    {
        ConfirmOrder => !Confirmed && Ready(c),
        BoostOrder boost => (c.Mission.Spawn(boost.Wave)?.Boosts ?? 0) < boost.PerSpawn(c.T),
        _ => throw new InvalidOperationException($"{c.Step.Name}: the order {order.GetType().Name} has no runtime"),
    };

    /// <summary>Spec 2637: runs an order (ContentOrderInput), on every machine. An order that is not enabled now does nothing.</summary>
    internal void RunOrder(StepContext c, int index, int playerIndex)
    {
        var order = c.Def.Orders[index].Order;
        if (!Enabled(c, order))
        {
            Log.Info($"content step {c.Step.Name}: order {index} from player {playerIndex} does not apply now");
            return;
        }
        switch (order)
        {
            case ConfirmOrder:
                Confirmed = true;
                break;
            case BoostOrder boost:
                var wave = c.Mission.StateOf(boost.Wave);
                wave.Boosts++;
                wave.BoostShips += boost.Ships(c.T);
                wave.BoostTiers += boost.Tiers(c.T);
                PayBonus += boost.Pay(c.T);
                break;
        }
        Log.Info($"content step {c.Step.Name}: player {playerIndex} ran order {index} ({order.GetType().Name}); money x{PayFactor(c):0.00}");
        ContentTelemetry.Order(c.Mission, c.Step.Name, index, playerIndex);
        c.Track.Changed();
    }

    /// <summary>The markers that the running step owns (the escort's alone ring).</summary>
    internal virtual IEnumerable<ObjectID> Markers => [];

    /// <summary>Each sim tick in the mission's system while the step runs. Returns where the step completed, or null while it runs.</summary>
    internal abstract Vector2? Tick(StepContext c);

    /// <summary>Each sim tick while the step runs and the players are in another system (a hand-over's lost check, spec 1103).</summary>
    internal virtual void Away(StepContext c) { }

    /// <summary>The objective lines of the running step. Default: the step line.</summary>
    internal virtual void Lines(StepContext c, List<Objective.DisplayLine> lines) => c.Mission.AddLine(c, lines, c.Def.LineText, CompletionState.InProgress);

    /// <summary>The area of the mission's map ring (spec 1972, 2293), or null.</summary>
    internal virtual Circle? Area(StepContext c) => null;

    /// <summary>The ship that the step moves or waits for (a Meet, a Deliver), or null.</summary>
    internal virtual ObjectiveTargetShip? StepShip(StepContext c) => null;

    /// <summary>The mission part that the step watches on a live hull (a Recover), or null. Tests act on it.</summary>
    internal virtual Cosmoteer.Ships.Parts.Part? StepPart(StepContext c) => null;

    /// <summary>Screenshots: the straight route of the step's ship (from, to), or null.</summary>
    internal virtual (Vector2 From, Vector2 To)? Route(StepContext c) => null;

    /// <summary>Tests (ms_goto): where the players go for this step. Default: the middle of its map area.</summary>
    internal virtual Vector2? Where(StepContext c) => Area(c)?.Center;

    /// <summary>Tests (ms_step): finishes the step the way a player would. Single player.</summary>
    internal abstract void Finish(StepContext c);

    /// <summary>The value of a step token of this step (spec 2618), or null when the token is not of this kind.</summary>
    internal virtual string? Fill(StepContext c, Token token) => null;

    /// <summary>Tests (ms_m_&lt;name&gt;): a measure of the running step, or null when the step has no measure of that name.</summary>
    internal virtual double? Measure(StepContext c, string name) => null;

    /// <summary>Spec 2292: the place that a click on the line shows, or null.</summary>
    internal virtual Missions.FocusTarget? Focus(StepContext c) => null;

    /// <summary>The forms of an item that the mission takes back when it leaves the log while this step runs (spec 1101, 1144).</summary>
    internal virtual IEnumerable<ResourceId> Cargo(StepContext c) => [];

    /// <summary>Spec 2677: the step keeps a ship or a place alive, so leaving it behind brings the "they blame you" news.</summary>
    internal virtual bool Guards(StepContext c) => false;

    /// <summary>Tests (ms_clock): adds seconds to the step's clock. Single player.</summary>
    internal virtual void AddClock(StepContext c, double seconds) => throw new InvalidOperationException($"{c.Step.Name}: the step has no clock");

    /// <summary>Spec 141: the share of the pay that leaving now keeps; 0 while the players cannot leave early.</summary>
    internal virtual float Earned(StepContext c) => 0f;

    /// <summary>Spec 2618: a step token: the tokens of every step kind (the pay factor), then the tokens of the kind.</summary>
    internal string? FillToken(StepContext c, Token token) => token.Key switch
    {
        TokenKey.PayFactor => PayFactor(c).ToString("0.00", CultureInfo.InvariantCulture),
        TokenKey.BoostPercent => Whole(100.0 * c.Def.Orders.Select(o => o.Order).OfType<BoostOrder>().Single().Pay(c.T) + 0.5),
        _ => Fill(c, token),
    };

    /// <summary>Spec 141, 2637: the money factor on top of the share: 1 plus what Boost orders added.</summary>
    internal float PayFactor(StepContext c) => 1f + PayBonus;

    /// <summary>Spec 141: the confirmed leave (LeaveEarlyInput), on every machine. A step without an early leave does nothing.</summary>
    internal virtual void Leave(StepContext c, int playerIndex) =>
        Log.Info($"content step {c.Step.Name}: leave from player {playerIndex} does not apply to this step");

    /// <summary>A clock as m:ss, never below 0.</summary>
    internal static string Clock(double seconds)
    {
        int s = Math.Max(0, (int)Math.Ceiling(seconds));
        return string.Create(CultureInfo.InvariantCulture, $"{s / 60}:{s % 60:00}");
    }

    internal static string Whole(double value) => ((int)Math.Floor(value)).ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Spec 2635: where the effects of a trigger row happen: a point, and for a row with a heading (AtShare of a Deliver) the direction in
/// radians and how far the ship still has to go.
/// </summary>
internal readonly record struct EffectPlace(Vector2 At, float? Heading = null, float Reach = float.PositiveInfinity);

/// <summary>C4: why a step stops running.</summary>
internal enum StepEnd
{
    Done,
    /// <summary>The players left with <see cref="Leave.Skip"/>.</summary>
    Skipped,
    /// <summary>Its track ended before the step did (End, <see cref="Leave.EndWithoutPay"/>).</summary>
    TrackEnded,
    /// <summary>The mission failed.</summary>
    Failed,
}

/// <summary>A step runtime that knows its definition type.</summary>
internal abstract class StepRun<TDef> : StepRun where TDef : StepDef
{
    internal static TDef Def(StepContext c) => c.Def as TDef ?? throw new InvalidOperationException($"{c.Step.Name}: the step is a {c.Def.GetType().Name}, not a {typeof(TDef).Name}");
}

/// <summary>What a step runtime works with: the mission, its track and step, the game, and the sim when one runs.</summary>
internal readonly record struct StepContext(ContentObjective Mission, ContentSteps Track, Step Step, GameRoot Game)
{
    internal StepDef Def => Step.Required;
    internal SimRoot Sim => Game.Sim ?? throw new InvalidOperationException("no sim");
    internal Tunables T => ContentRuntime.TunablesFor(Game);
    internal float Dt => (float)Sim.FixedUpdater.Interval.Seconds;
    /// <summary>True when the players are in the mission's system.</summary>
    internal bool Here => Game.Sim?.MapNode?.UniqueID == Mission.NodeId;
}
