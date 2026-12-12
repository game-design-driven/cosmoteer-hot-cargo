using Cosmoteer.Game;

namespace HotCargo.Content;

/// <summary>Spec 2630: a step of a mission.</summary>
public sealed class Step : Handle<StepDef>
{
    internal override string Kind => "step";
}

/// <summary>
/// Spec 2630, 2632: what a step is. Make one with a factory of <see cref="Steps"/>, then add options with the builder methods. Each
/// builder method returns a new definition.
/// </summary>
public abstract record StepDef
{
    internal Text? LineText { get; init; }
    internal Leave LeavePolicy { get; init; } = Leave.Pause;
    internal IReadOnlyList<Effect> OnEndEffects { get; init; } = [];
    /// <summary>Spec 2635, 2636: the trigger rows, in row order. The content objective runs them after each tick of the step.</summary>
    internal IReadOnlyList<TriggerRow> Rows { get; init; } = [];
    /// <summary>Spec 2630: the vanilla TimeLimit around the step, in seconds; null: none.</summary>
    internal float? TimeLimitSeconds { get; init; }
    /// <summary>Spec 2637: the order lines, in order. A click sends the order; it runs only while it is enabled.</summary>
    internal IReadOnlyList<OrderRow> Orders { get; init; } = [];

    /// <summary>The objective line.</summary>
    public StepDef Line(Text text) => this with { LineText = text };

    /// <summary>What happens while the players are out of the step's system.</summary>
    public StepDef OnLeave(Leave policy) => this with { LeavePolicy = policy };

    /// <summary>A trigger row (spec 2635): the effects run when the step completes, at the place where it completes.</summary>
    public StepDef OnEnd(params Effect[] effects) => this with { OnEndEffects = effects };

    /// <summary>A trigger row (spec 2635): the effects run once, in the first tick of the step, at the step's place.</summary>
    public StepDef OnStart(params Effect[] effects) => this with { Rows = [.. Rows, new OnStartRow(effects)] };

    /// <summary>
    /// A trigger row (spec 2635): the effects run each time the step's clock passes a multiple of the seconds, at the step's place. Only a
    /// step with a clock has the row: the clock of a <see cref="Steps.Stay"/> is the held time.
    /// </summary>
    public StepDef Every(Tuned<float> seconds, params Effect[] effects) => this with { Rows = [.. Rows, new EveryRow(seconds, null, effects)] };

    /// <summary>An <see cref="Every(Tuned{float}, Effect[])"/> row whose first fire is at <paramref name="first"/> seconds of the clock, then one every interval.</summary>
    public StepDef Every(Tuned<float> seconds, Tuned<float> first, params Effect[] effects) => this with { Rows = [.. Rows, new EveryRow(seconds, first, effects)] };

    /// <summary>
    /// A trigger row (spec 2635): the effects run once, in the first tick in which the step's share reaches the value. A
    /// <see cref="Steps.Deliver"/> has the share of its route, which counts only while a guarded role is guarded (requirement 1889); the
    /// effects run at the step's ship, heading to its destination. A <see cref="Steps.Mine"/> has the share of its ore goal, which counts
    /// only while its miner is guarded; the effects run at the miner.
    /// </summary>
    public StepDef AtShare(Tuned<float> share, params Effect[] effects) => this with { Rows = [.. Rows, new AtShareRow(share, effects)] };

    /// <summary>Spec 2630: the step fails when it runs longer than the seconds (vanilla TimeLimit; only it gives the result Timeout).</summary>
    public StepDef TimeLimit(float seconds) => this with { TimeLimitSeconds = seconds };

    /// <summary>Spec 2637: a clickable order line, shown while the order is enabled. A click runs the order on every machine.</summary>
    public StepDef Order(Text text, OrderDef order) => this with { Orders = [.. Orders, new OrderRow(text, order)] };

    /// <summary>Spec 2637: the step has a rule that a <see cref="global::HotCargo.Content.Orders.Confirm"/> order can wait for.</summary>
    internal virtual bool CanConfirm => false;

    /// <summary>The spawns that the step reads (spec 2661): they must exist before the step runs.</summary>
    internal abstract IEnumerable<Spawn> Reads { get; }

    /// <summary>Every effect of the step: its end row, then its trigger rows.</summary>
    internal IEnumerable<Effect> AllEffects => OnEndEffects.Concat(Rows.SelectMany(r => r.Effects));

    /// <summary>The spawn whose ships the step names (the map, telemetry), or null.</summary>
    internal virtual Spawn? ShipSpawn => null;

    /// <summary>Spec 2635: the step has a clock for <see cref="Every"/>.</summary>
    internal virtual bool HasClock => false;

    /// <summary>Spec 2635: the step has a share for <see cref="AtShare"/>.</summary>
    internal virtual bool HasShare => false;

    /// <summary>A new runtime of the step, with its saved state (spec 2630). Null for a vanilla objective.</summary>
    internal abstract StepRun? NewRun();

    /// <summary>
    /// Spec 2633: why a ship that the step needs is gone, or null. It works before the step runs, so a dead courier, a lost hulk or a dead
    /// station also removes the offer (ContentObjective.CheckExpired). It stops after the step ends. A spawn that does not exist yet is not gone.
    /// </summary>
    internal virtual string? Gone(ContentObjective mission, GameRoot game) => null;

    /// <summary>
    /// Spec 1107: one unit of the item that the mission puts into the first ship of the spawn the first time that ship is live, from the
    /// mission's start on, also before the step's turn (the players can salvage the ship early). Null: none.
    /// </summary>
    internal virtual (Spawn Ship, ResourceId Item)? Seed => null;

    /// <summary>Spec 1101: the item that the accept loads into a ship of the accepting player, or null.</summary>
    internal virtual ResourceId? GivenOnAccept => null;

    /// <summary>Spec 1330: the item of the step that scavengers and thieves leave alone while the mission runs, or null.</summary>
    internal virtual ResourceId? KeptItem => null;
}

/// <summary>Spec 2635: a trigger row of a step.</summary>
internal abstract record TriggerRow(IReadOnlyList<Effect> Effects);
internal sealed record OnStartRow(IReadOnlyList<Effect> Effects) : TriggerRow(Effects);
internal sealed record EveryRow(Tuned<float> Seconds, Tuned<float>? First, IReadOnlyList<Effect> Effects) : TriggerRow(Effects);
internal sealed record AtShareRow(Tuned<float> Share, IReadOnlyList<Effect> Effects) : TriggerRow(Effects);

/// <summary>Spec 2637: an order line of a step: its text and what the order does.</summary>
internal sealed record OrderRow(Text Text, OrderDef Order);

/// <summary>Spec 2637: what an order does. Make one with <see cref="Orders"/>.</summary>
public abstract record OrderDef;

/// <summary>
/// Spec 2637: the step's own rule is met, but the step waits for this click to complete (Listening Post: the scout is in scan range, and
/// the players start the scan). Enabled while the rule is met. Only a step kind with such a rule takes it (a Deliver).
/// </summary>
public sealed record ConfirmOrder : OrderDef;

/// <summary>
/// Spec 2637: each click adds Ships and Tiers to the next spawn of the wave and Pay to the money factor of the step (Listening Post
/// intensive scans). At most PerSpawn clicks before each spawn of the wave. The factor applies when the step completes, also with an
/// early leave (spec 141).
/// </summary>
public sealed record BoostOrder(Spawn Wave, Tuned<int> PerSpawn, Tuned<float> Ships, Tuned<float> Tiers, Tuned<float> Pay) : OrderDef;

/// <summary>Spec 2637: order factories.</summary>
public static class Orders
{
    public static OrderDef Confirm { get; } = new ConfirmOrder();

    public static OrderDef Boost(Spawn wave, Tuned<int> perSpawn, Tuned<float> ships, Tuned<float> tiers, Tuned<float> pay) =>
        new BoostOrder(wave, perSpawn, ships, tiers, pay);
}

/// <summary>
/// Completes when a ship of the subject is within the radius of the place, center to center (spec 2632). A ship place moves with its
/// ship, and the step ends where its ships are gone. With a search radius, the map shows a circle of that radius that holds the place,
/// with its center away from the place (Find the Lair, spec 224).
/// </summary>
public sealed record ReachStep(Fleet Who, Spawn Place, Tuned<float> Radius, float Search) : StepDef
{
    /// <summary>How the distance to the place is measured: center to center, or from the hull of the human ship.</summary>
    public Measure Measure { get; init; } = Measure.Center;
    /// <summary>
    /// Spec 2443: the step ends after this many game seconds in the place's system. Then it completes when a human ship is within the
    /// stasis live range of the place (it sees what comes), else the mission fails with <see cref="Unseen"/>. Null: no deadline.
    /// </summary>
    public Tuned<float>? Deadline { get; init; }
    /// <summary>The line that the players see when the deadline passes with nobody near.</summary>
    public Text? Unseen { get; init; }

    internal override IEnumerable<Spawn> Reads => [Place];
    internal override StepRun NewRun() => new ReachRun();
}

/// <summary>
/// Spec 2440 to 2446: the ships of the convoy spawn run from the entry of the pass, through its center, to the exit, at the pace of a
/// schedule point that reaches the exit after <see cref="RunSeconds"/> (times <see cref="FactorPerHullTier"/> for each tier that the
/// largest hull is above the convoy tier). The ships of <see cref="Guards"/> keep near the lead ship. Completes when every convoy ship is
/// dead; fails when one arrives at the exit (requirement 1877). The entry and the exit lie <see cref="RunLength"/> from the pass center,
/// on the line from the system center. The trigger rows run at the entry, heading to the pass.
/// </summary>
public sealed record InterceptStep(Spawn Convoy, Spawn Pass, Tuned<float> RunLength, Tuned<float> RunSeconds) : StepDef
{
    public Tuned<float> FactorPerHullTier { get; init; } = _ => 1f;
    /// <summary>Escort ships that keep near the lead convoy ship. Null: none.</summary>
    public Spawn? Guards { get; init; }
    /// <summary>The chat line when a convoy ship gets through.</summary>
    public Text? Through { get; init; }

    internal override IEnumerable<Spawn> Reads => [Pass];
    internal override StepRun NewRun() => new InterceptRun();
    internal override Spawn? ShipSpawn => Convoy;
}

/// <summary>
/// Completes when every ship of the spawn is a wreck, taken or gone (spec 2632). On a spawn of the offer it is the vanilla objective:
/// the game writes its danger tier and its target area, and its line unless the step has a line. The area is a marker spawn of the offer.
/// </summary>
public sealed record DefeatStep(Spawn Target, Spawn? Area) : StepDef
{
    /// <summary>On the vanilla objective: its tier, for the danger and the pay, is the targets' tier plus this.</summary>
    public int TierOffset { get; init; }
    /// <summary>On the vanilla objective: the tier is the summed value of the targets, so more ships pay more (vanilla ValueSum, spec 336).</summary>
    public bool SumValue { get; init; }
    /// <summary>On the vanilla objective: a target that surrenders counts as defeated (vanilla AllowSurrender). Hot Cargo targets do not by default.</summary>
    public bool Surrender { get; init; }

    internal override IEnumerable<Spawn> Reads => Area is { } a ? [Target, a] : [Target];
    internal override StepRun NewRun() => new DefeatRun();
    internal override Spawn? ShipSpawn => Target;
}

/// <summary>
/// Spec 2632: a human ship stays within the radius of each object of the place. The clock of each object adds up over visits; the
/// step completes when every object has its seconds. Options: a working part that the ship needs, a measure, a loss rule, and an item
/// that the ship gets at the end.
/// </summary>
public sealed record StayStep(Fleet Who, Spawn Place, Tuned<float> Radius, Tuned<float> Seconds) : StepDef
{
    public Measure Measure { get; init; } = Measure.Center;
    /// <summary>A part kind that must work on the ship that stays.</summary>
    public Works Needs { get; init; } = Works.Any;
    /// <summary>After the first entry, the step fails when the place stays empty this long. Null: never.</summary>
    public Tuned<float>? LostSeconds { get; init; }
    /// <summary>When the clock is full, the ship that stays gets one unit. With no room the step waits.</summary>
    public ResourceId? Gives { get; init; }
    /// <summary>The line before the first entry. Null: the step line.</summary>
    public Text? Before { get; init; }
    /// <summary>A second line while the current object has time on its clock.</summary>
    public Text? Progress { get; init; }
    /// <summary>A second line while the place is empty after the first entry.</summary>
    public Text? Empty { get; init; }
    /// <summary>A second line while the ship that filled the clock has no room for <see cref="Gives"/>.</summary>
    public Text? NoRoom { get; init; }
    /// <summary>The line that the players see when the place is lost.</summary>
    public Text? LostText { get; init; }
    /// <summary>
    /// Spec 141: the players can leave early and keep a share of the pay: one share for each whole interval of this many held seconds, of
    /// all the intervals of the step. A line offers it once a share is earned; a confirm dialog sends it. Null: no early leave.
    /// </summary>
    public Tuned<float>? LeaveEarly { get; init; }
    /// <summary>A ship place holds where it is when the step starts (the Listening Post scout at its scan spot). False: it keeps its orders.</summary>
    public bool Holds { get; init; }

    internal override IEnumerable<Spawn> Reads => [Place];
    internal override StepRun NewRun() => new StayRun();
    internal override bool HasClock => true;

    /// <summary>A ship place moves with its ship; the step fails when the ship is gone (the hold-out target).</summary>
    internal override string? Gone(ContentObjective mission, GameRoot game) =>
        Place.Definition is ShipsSpawn && mission.ShipGone(game, Place, hull: false) ? "target_lost" : null;
}

/// <summary>Spec 2632: a human ship that holds the item is outside every heat zone. Fails when no unit is left in the fleet or loose.</summary>
public sealed record EscapeStep(ResourceId Item) : StepDef
{
    /// <summary>The line that the players see when the item is lost.</summary>
    public Text? LostText { get; init; }

    internal override IEnumerable<Spawn> Reads => [];
    internal override StepRun NewRun() => new EscapeRun();
}

/// <summary>
/// Spec 2632: the ship of the spawn comes to the nearest player ship, hails, and waits for the shared choice "Ready" (requirements 1850 to
/// 1855). The step line shows before the hail, the answer line after it.
/// </summary>
public sealed record MeetStep(Spawn Ship) : StepDef
{
    /// <summary>The line after the ship hailed the players.</summary>
    public Text? Answer { get; init; }

    internal override IEnumerable<Spawn> Reads => [Ship];
    internal override StepRun NewRun() => new MeetRun();
    internal override Spawn? ShipSpawn => Ship;
    internal override string? Gone(ContentObjective mission, GameRoot game) => mission.ShipGone(game, Ship, hull: false) ? "ship_lost" : null;
}

/// <summary>
/// Spec 2431 to 2433: the players defend the ship of the spawn from the attackers. The ship follows the nearest player ship, and a red
/// ring follows the ship. The step completes when no attacker is alive, and fails when the ship is gone. A trigger row of the step spawns
/// the attackers, so the step does not read them before it runs. The trigger rows run at the ship.
/// </summary>
public sealed record DefendStep(Spawn Ship, Spawn Attackers) : StepDef
{
    internal override IEnumerable<Spawn> Reads => [Ship];
    internal override StepRun NewRun() => new DefendRun();
    internal override Spawn? ShipSpawn => Ship;
    internal override string? Gone(ContentObjective mission, GameRoot game) => mission.ShipGone(game, Ship, hull: false) ? "ship_lost" : null;
}

/// <summary>
/// Spec 2632: the ship of the spawn arrives at the destination (requirement 1877): the hull gap to a ship, or to a point of a marker, is
/// at most Mechanics.DeliveryRadius. Fails when the ship is gone or the destination ship dies. The role moves the ship (spec 2639).
/// </summary>
public sealed record DeliverStep(Spawn Ship, Spawn To, Role Role) : StepDef
{
    /// <summary>
    /// The ship arrives when its center is within this distance of the destination's place, instead of the hull gap of requirement 1877
    /// (Listening Post: the scan range of the base). Null: the hull gap.
    /// </summary>
    public Tuned<float>? Within { get; init; }

    internal override IEnumerable<Spawn> Reads => [Ship, To];
    /// <summary>With a Confirm order, an arrived ship waits for the click.</summary>
    internal override bool CanConfirm => true;
    internal override StepRun NewRun() => new DeliverRun();
    internal override Spawn? ShipSpawn => Ship;
    internal override bool HasShare => true;

    internal override string? Gone(ContentObjective mission, GameRoot game) =>
        mission.ShipGone(game, Ship, hull: Role.ByHull) ? "ship_lost" : mission.ShipGone(game, To, hull: false) ? "destination_lost" : null;
}

/// <summary>Spec 2639: what moves the ship of a <see cref="DeliverStep"/>.</summary>
public abstract record Role
{
    /// <summary>The ship is junk (a towed hulk): it stays while its hull exists, live or in stasis (spec 2631).</summary>
    internal virtual bool ByHull => false;

    /// <summary>A new runtime of the role, with its saved state (spec 2639).</summary>
    internal abstract RoleRun NewRun();
}

/// <summary>Spec 2639: a role that runs the guard rule (requirements 1881 to 1885): alone, the ship holds, and after the seconds raiders take it.</summary>
public abstract record GuardedRole(Tuned<float> LostSeconds) : Role;

/// <summary>
/// Spec 2639: the escort flies the route at the pace of the nearest player ship and holds alone. With a stop on the way when the straight
/// route passes a sun too close.
/// </summary>
public sealed record EscortRole(Tuned<float> LostSeconds) : GuardedRole(LostSeconds)
{
    /// <summary>Spec 1864: guarded, the escort stops for loose ore of the field's ore within the radius of its hull. Null: it never stops.</summary>
    public OrePickup? Collects { get; init; }

    internal override RoleRun NewRun() => new EscortRun();
}

/// <summary>Spec 1864: loose ore of the ore of a <see cref="FieldSpawn"/>, within the radius of the ship's hull.</summary>
public sealed record OrePickup(Spawn Field, Tuned<float> Radius);

/// <summary>Spec 2639: the ship follows the nearest player ship, and holds alone.</summary>
public sealed record LeadRole(Tuned<float> LostSeconds) : GuardedRole(LostSeconds)
{
    internal override RoleRun NewRun() => new LeadRun();
}

/// <summary>Spec 2639: the ship follows the nearest player ship in its system, with no guard rule (the Listening Post scout).</summary>
public sealed record FollowRole : Role
{
    internal override RoleRun NewRun() => new FollowRun();
}

/// <summary>
/// Spec 2639: no AI: the ship moves only by tow or push, or with the players' crew aboard. A hulk (junk) stays while its hull exists; a
/// live ship is lost when it dies.
/// </summary>
public sealed record TowedRole(bool Hulk) : Role
{
    internal override bool ByHull => Hulk;
    internal override RoleRun NewRun() => new TowedRun();
}

/// <summary>Spec 2639: role factories.</summary>
public static class Roles
{
    public static EscortRole Escort(Tuned<float> lostSeconds) => new(lostSeconds);
    public static Role Lead(Tuned<float> lostSeconds) => new LeadRole(lostSeconds);
    public static Role Follow { get; } = new FollowRole();
    /// <summary>A towed hulk (junk).</summary>
    public static Role Towed { get; } = new TowedRole(Hulk: true);
    /// <summary>A live ship with a dead drive (the Dead in Space freighter, spec 88).</summary>
    public static Role DeadDrive { get; } = new TowedRole(Hulk: false);
}

/// <summary>
/// Spec 137, 1862: the miner of the spawn mines the ore of the field spawn with its laser, only inside the field and only while guarded,
/// and takes in loose ore of that ore near it (also ore that players drop). The goal is its hold room for the ore, up to Goal. The share
/// (for AtShare rows) is the share of the goal in its hold, and it counts only while the miner is guarded. The step completes when the
/// goal is in and every AtShare row fired, or the field has no rock with the ore left (see <see cref="DrySendsWaves"/>). It fails when the
/// miner is gone.
/// </summary>
public sealed record MineStep(Spawn Miner, Spawn Field, Tuned<int> Goal, MineGuard Guard) : StepDef
{
    /// <summary>Spec 1864: the radius around the miner's hull in which it takes in loose ore.</summary>
    public Tuned<float> CollectRadius { get; init; } = _ => 1500f;
    /// <summary>Game seconds between two work steps of the miner (orders, the ore count).</summary>
    public Tuned<float> WorkSeconds { get; init; } = _ => 0.5f;
    /// <summary>Spec 137: with the ore in, the step also waits until no ship of this spawn is alive (the raiders). Null: it does not wait.</summary>
    public Spawn? Clear { get; init; }
    /// <summary>
    /// Spec 137: a field with no rock of the ore left counts as the goal, so the AtShare rows that did not fire yet fire at once. False
    /// (spec 1863): those rows never fire, and the step completes.
    /// </summary>
    public bool DrySendsWaves { get; init; }
    /// <summary>Spec 141: after the first AtShare row fired, the players can leave early and keep the share of the goal in the hold.</summary>
    public bool LeaveEarly { get; init; }
    /// <summary>A second line while the miner waits for a guard (<see cref="MineGuard.Near"/> only).</summary>
    public Text? Waits { get; init; }
    /// <summary>The line instead of the step line while the ore is in and ships of <see cref="Clear"/> are alive.</summary>
    public Text? Clearing { get; init; }

    internal override IEnumerable<Spawn> Reads => [Miner, Field];
    internal override StepRun NewRun() => new MineRun();
    internal override Spawn? ShipSpawn => Miner;
    internal override bool HasShare => true;
    internal override string? Gone(ContentObjective mission, GameRoot game) => mission.ShipGone(game, Miner, hull: false) ? "ship_lost" : null;
}

/// <summary>What guards the miner of a <see cref="MineStep"/>.</summary>
public abstract record MineGuard
{
    /// <summary>Spec 137: a player ship within the radius of the miner's hull. Alone, the miner stops work.</summary>
    public static MineGuard Near(Tuned<float> radius) => new NearMineGuard(radius);

    /// <summary>
    /// Spec 1881 to 1886: the escort guard rule, where a player ship in the field also guards. Alone, the miner holds, raiders find it, and
    /// after the seconds raiders take it.
    /// </summary>
    public static MineGuard Escort(Tuned<float> lostSeconds) => new EscortMineGuard(lostSeconds);
}

internal sealed record NearMineGuard(Tuned<float> Radius) : MineGuard;
internal sealed record EscortMineGuard(Tuned<float> LostSeconds) : MineGuard;

/// <summary>
/// Spec 2632: the vanilla DeliverResources objective: the players bring units of a resource to the station (an existing spawn), with the
/// vanilla line and delivery. The amount is a random count from Min to Max.
/// </summary>
public sealed record BringStep(ResourceId Resource, int Min, int Max, Spawn To) : StepDef
{
    /// <summary>A marker spawn that the map shows as the place to collect the resource.</summary>
    public Spawn? Area { get; init; }

    internal override IEnumerable<Spawn> Reads => Area is { } area ? [To, area] : [To];
    internal override StepRun? NewRun() => null;
}

/// <summary>Spec 2632: the vanilla ProtectShips objective: the mission fails when a ship of the spawn dies. Put it beside the real work.</summary>
public sealed record ProtectStep(Spawn Target) : StepDef
{
    internal override IEnumerable<Spawn> Reads => [Target];
    internal override StepRun? NewRun() => null;
}

/// <summary>
/// Spec 135, 2632: the players take the ship of the spawn intact. It completes when the ship surrenders to them (they accept in comms) or
/// becomes a player ship (their crew claim the wreck). A wreck that nobody claims yet is no loss.
/// </summary>
public sealed record TakeStep(Spawn Target) : StepDef
{
    /// <summary>A marker spawn around the ship: the step reveals it when it starts, and the line's click shows it while the ship is off radar.</summary>
    public Spawn? Area { get; init; }

    internal override IEnumerable<Spawn> Reads => Area is { } area ? [Target, area] : [Target];
    internal override StepRun NewRun() => new TakeRun();
    internal override Spawn? ShipSpawn => Target;

    /// <summary>
    /// The hull is gone from its system (destroyed or salvaged away). While the step runs, its run knows the ship: vanilla clears the
    /// spawn's ship ID when the players claim the wreck.
    /// </summary>
    internal override string? Gone(ContentObjective mission, GameRoot game) =>
        (mission.RunOf(this) is TakeRun run ? run.Gone(mission, game) : mission.ShipGone(game, Target, hull: true)) ? "target_lost" : null;
}

/// <summary>
/// Spec 133, 1108, 2632: a mission part on the spawn's ship; the players recover it intact as one unit of the item. The part goes onto
/// the ship's hull when the ship is first live, and it moves with a split. Cut off, it floats as debris; salvaged, or jettisoned when the
/// ship surrenders, one unit of the item drops loose. The step completes when a ship of the players picks the unit up. It fails when the
/// part is destroyed, the ship that holds it is gone, or the loose unit is gone.
/// </summary>
public sealed record RecoverStep(Spawn From, ResourceId Item, PartId Part) : StepDef
{
    /// <summary>A marker spawn around the ship: the step reveals it when it starts.</summary>
    public Spawn? Area { get; init; }
    /// <summary>The line while the unit floats loose.</summary>
    public Text? LooseText { get; init; }
    /// <summary>The line that the players see when the part or the unit is lost.</summary>
    public Text? LostText { get; init; }

    internal override IEnumerable<Spawn> Reads => Area is { } area ? [From, area] : [From];
    internal override StepRun NewRun() => new RecoverRun();
    internal override Spawn? ShipSpawn => From;

    /// <summary>The ship is gone before the part is loose. While the step runs, its run knows the ship that holds the part (after a split).</summary>
    internal override string? Gone(ContentObjective mission, GameRoot game) =>
        (mission.RunOf(this) is RecoverRun run ? run.Gone(mission, game) : mission.ShipGone(game, From, hull: true)) ? "target_lost" : null;
}

/// <summary>
/// Spec 2632, 1100 to 1103, 2380: an exchange with the contact ship (<see cref="HandOverRun"/>). With an item, the contact's comms page
/// takes one unit; the players recover it first unless the accept gives it. With a ship, the players bring that ship to the contact, which
/// takes it once no player crew is aboard. The step fails when the contact dies, the ship is gone, or the item is lost.
/// </summary>
public sealed record HandOverStep(Spawn Contact) : StepDef
{
    /// <summary>The item that the contact takes. Null: the step line names the exchange.</summary>
    public ResourceId? Item { get; init; }
    /// <summary>The Hail page (HailTarget = Contact) that the contact shows; its outcome with HandOver = true completes the step.</summary>
    public Page? Page { get; init; }
    /// <summary>The accept loads the item into a ship of the accepting player. False: the players recover it first.</summary>
    public bool GiveOnAccept { get; init; }
    /// <summary>The ship that the players bring to the contact. It needs no page.</summary>
    public Spawn? Ship { get; init; }
    /// <summary>A marker spawn that the map shows for the contact until a human ship has the contact on radar.</summary>
    public Spawn? Area { get; init; }
    /// <summary>The ship spawn whose storage holds the item at the start (a hull without storage gets a bay); the players recover it there.</summary>
    public Spawn? Source { get; init; }

    internal override IEnumerable<Spawn> Reads => new[] { Contact, Ship, Area, Source }.OfType<Spawn>();
    internal override StepRun NewRun() => new HandOverRun();

    /// <summary>
    /// The contact is dead, or the ship to deliver is no longer in the mission's system. Only while the step runs: an offer whose contact
    /// died stays, and the step fails when its turn comes (spec 1103).
    /// </summary>
    internal override string? Gone(ContentObjective mission, GameRoot game) =>
        mission.RunOf(this) is not HandOverRun ? null
        : mission.ShipGone(game, Contact, hull: false) ? "contact_lost"
        : Ship is { } ship && mission.ShipGone(game, ship, hull: true) ? "ship_lost" : null;

    internal override (Spawn Ship, ResourceId Item)? Seed => Source is { } source && Item is { } item ? (source, item) : null;
    internal override ResourceId? GivenOnAccept => GiveOnAccept ? Item : null;
    internal override ResourceId? KeptItem => Item;
}

/// <summary>Spec 2633: branches that run at the same time (vanilla AnyOrder). Each branch runs its steps in order.</summary>
public sealed record AllStep(IReadOnlyList<IReadOnlyList<Step>> Branches) : StepDef
{
    internal override IEnumerable<Spawn> Reads => [];
    internal override StepRun? NewRun() => null;
}

/// <summary>The vanilla pay step (spec 2627).</summary>
public sealed record CollectPayStep : StepDef
{
    /// <summary>The ship that pays, in its comms (vanilla ContactShipTag). The pay expires when it dies. Null: any station of the system.</summary>
    public Spawn? Contact { get; init; }

    internal override IEnumerable<Spawn> Reads => Contact is { } contact ? [contact] : [];
    internal override StepRun? NewRun() => null;
}

/// <summary>Spec 2631: how a distance to a ship is measured.</summary>
public enum Measure
{
    /// <summary>From the ship's center.</summary>
    Center,
    /// <summary>From the ship's hull (its bounding circle).</summary>
    Hull,
    /// <summary>From the human ship's center to the hull of the place's ship (the hold-out guard rule, spec 132).</summary>
    ToHull,
}

/// <summary>Spec 2632: a part kind that must work on a ship.</summary>
public enum Works
{
    Any,
    /// <summary>A part with a sensor that works now: crewed, powered, not damaged off.</summary>
    Sensor,
}

/// <summary>Spec 2632: step factories.</summary>
public static class Steps
{
    /// <param name="search">With a value above 0, the map shows a search circle of this radius instead of the place.</param>
    public static ReachStep Reach(Fleet who, Spawn place, Tuned<float> radius, float search = 0) => new(who, place, radius, search);

    public static ReachStep Reach(Fleet who, Spawn place, float radius) => new(who, place, _ => radius, 0);

    /// <summary>The convoy runs through the pass to its exit; the players stop every ship of it (spec 2440).</summary>
    public static InterceptStep Intercept(Spawn convoy, Spawn pass, Tuned<float> runLength, Tuned<float> runSeconds) => new(convoy, pass, runLength, runSeconds);

    public static DefeatStep Defeat(Spawn target, Spawn? area = null, int tierOffset = 0, bool sumValue = false) =>
        new DefeatStep(target, area) { TierOffset = tierOffset, SumValue = sumValue };

    /// <summary>A human ship stays within the radius of each object of the place for the seconds, added up over visits.</summary>
    public static StayStep Stay(Fleet who, Spawn place, Tuned<float> radius, Tuned<float> seconds) => new(who, place, radius, seconds);

    /// <summary>The ship comes to the players and waits for "Ready".</summary>
    public static MeetStep Meet(Spawn ship) => new(ship);

    /// <summary>The players defend the ship from the attackers; the ship follows them.</summary>
    public static DefendStep Defend(Spawn ship, Spawn attackers) => new(ship, attackers);

    /// <summary>The ship arrives at the destination; the role moves it.</summary>
    public static DeliverStep Deliver(Spawn ship, Spawn to, Role role) => new(ship, to, role);

    /// <summary>The miner mines the field's ore while guarded until the goal is in its hold (spec 137, 1862).</summary>
    public static MineStep Mine(Spawn miner, Spawn field, Tuned<int> goal, MineGuard guard) => new(miner, field, goal, guard);

    /// <summary>The mission fails when a ship of the spawn dies (vanilla ProtectShips).</summary>
    public static StepDef Protect(Spawn target) => new ProtectStep(target);

    /// <summary>The players bring Min to Max units of the resource to the station.</summary>
    public static BringStep Bring(ResourceId resource, int min, int max, Spawn to) => new(resource, min, max, to);

    /// <summary>A ship of the fleet takes the item out of every heat zone.</summary>
    public static EscapeStep Escape(ResourceId item) => new(item);

    /// <summary>The ship surrenders to the players or becomes theirs.</summary>
    public static TakeStep Take(Spawn target) => new(target);

    /// <summary>The players recover the mission part on the ship intact, as one unit of the item.</summary>
    public static RecoverStep Recover(ResourceId item, Spawn from, PartId part) => new(from, item, part);

    /// <summary>The contact's comms page takes one unit of the item, which the players hold or recover first.</summary>
    public static HandOverStep HandOver(ResourceId item, Spawn contact, Page page) => new(contact) { Item = item, Page = page };

    /// <summary>The contact's comms page completes the step (an outcome with HandOver = true); the page says what changes hands. The step needs a line.</summary>
    public static HandOverStep HandOver(Spawn contact, Page page) => new(contact) { Page = page };

    /// <summary>The players bring the ship to the contact, which takes it. The step needs a line.</summary>
    public static HandOverStep HandOverShip(Spawn ship, Spawn contact) => new(contact) { Ship = ship };

    /// <summary>The branches run at the same time; the step completes when every branch completes.</summary>
    public static StepDef All(params IReadOnlyList<Step>[] branches) => new AllStep(branches);

    /// <summary>The pay waits at a station until the players collect it (vanilla ReceiveRewards). With no pay it completes at once.</summary>
    public static Step CollectPay { get; } = CollectPayHandle();

    /// <summary>A <see cref="CollectPay"/> that only the contact pays, in its comms. The pay expires when the contact dies.</summary>
    public static CollectPayStep CollectPayAt(Spawn contact) => new() { Contact = contact };

    static Step CollectPayHandle()
    {
        var step = new Step { Id = "collect_pay", FullId = "hot_cargo/collect_pay", BuiltIn = true };
        step.Is(new CollectPayStep());
        return step;
    }
}
