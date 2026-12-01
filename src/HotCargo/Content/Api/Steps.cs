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
    /// <summary>Spec 2635: rows that fire each time the step's clock passes a multiple of the seconds.</summary>
    internal IReadOnlyList<EveryRow> EveryRows { get; init; } = [];

    /// <summary>The objective line.</summary>
    public StepDef Line(Text text) => this with { LineText = text };

    /// <summary>What happens while the players are out of the step's system.</summary>
    public StepDef OnLeave(Leave policy) => this with { LeavePolicy = policy };

    /// <summary>A trigger row (spec 2635): the effects run when the step completes, at the place where it completes.</summary>
    public StepDef OnEnd(params Effect[] effects) => this with { OnEndEffects = effects };

    /// <summary>
    /// A trigger row (spec 2635): the effects run each time the step's clock passes a multiple of the seconds, at the step's place. The
    /// clock of a <see cref="Steps.Stay"/> is the held time.
    /// </summary>
    public StepDef Every(Tuned<float> seconds, params Effect[] effects) => this with { EveryRows = [.. EveryRows, new EveryRow(seconds, effects)] };

    /// <summary>The spawns that the step reads (spec 2661): they must exist before the step runs.</summary>
    internal abstract IEnumerable<Spawn> Reads { get; }

    /// <summary>A new runtime of the step, with its saved state (spec 2630). Null for a vanilla objective.</summary>
    internal abstract StepRun? NewRun();
}

/// <summary>Spec 2635: a row of <see cref="StepDef.Every"/>.</summary>
internal sealed record EveryRow(Tuned<float> Seconds, IReadOnlyList<Effect> Effects);

/// <summary>
/// Completes when a ship of the subject is within the radius of the place, center to center (spec 2632). A ship place moves with its
/// ship, and the step ends where its ships are gone. With a search radius, the map shows a circle of that radius that holds the place,
/// with its center away from the place (Find the Lair, spec 224).
/// </summary>
public sealed record ReachStep(Fleet Who, Spawn Place, Tuned<float> Radius, float Search) : StepDef
{
    internal override IEnumerable<Spawn> Reads => [Place];
    internal override StepRun NewRun() => new ReachRun();
}

/// <summary>
/// Completes when every ship of the spawn is a wreck, taken or gone (spec 2632). On a spawn of the offer it is the vanilla objective:
/// the game writes its danger tier and its target area, and its line unless the step has a line. The area is a marker spawn of the offer.
/// </summary>
public sealed record DefeatStep(Spawn Target, Spawn? Area) : StepDef
{
    /// <summary>On the vanilla objective: its tier, for the danger and the pay, is the targets' tier plus this.</summary>
    public int TierOffset { get; init; }

    internal override IEnumerable<Spawn> Reads => Area is { } a ? [Target, a] : [Target];
    internal override StepRun NewRun() => new DefeatRun();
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

    internal override IEnumerable<Spawn> Reads => [Place];
    internal override StepRun NewRun() => new StayRun();
}

/// <summary>Spec 2632: a human ship that holds the item is outside every heat zone. Fails when no unit is left in the fleet or loose.</summary>
public sealed record EscapeStep(ResourceId Item) : StepDef
{
    /// <summary>The line that the players see when the item is lost.</summary>
    public Text? LostText { get; init; }

    internal override IEnumerable<Spawn> Reads => [];
    internal override StepRun NewRun() => new EscapeRun();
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
    internal override IEnumerable<Spawn> Reads => [];
    internal override StepRun? NewRun() => null;
}

/// <summary>Spec 2631: how a distance to a ship is measured.</summary>
public enum Measure
{
    /// <summary>From the ship's center.</summary>
    Center,
    /// <summary>From the ship's hull (its bounding circle).</summary>
    Hull,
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
    public static StepDef Reach(Fleet who, Spawn place, Tuned<float> radius, float search = 0) => new ReachStep(who, place, radius, search);

    public static StepDef Reach(Fleet who, Spawn place, float radius) => new ReachStep(who, place, _ => radius, 0);

    public static StepDef Defeat(Spawn target, Spawn? area = null, int tierOffset = 0) => new DefeatStep(target, area) { TierOffset = tierOffset };

    /// <summary>A human ship stays within the radius of each object of the place for the seconds, added up over visits.</summary>
    public static StayStep Stay(Fleet who, Spawn place, Tuned<float> radius, Tuned<float> seconds) => new(who, place, radius, seconds);

    /// <summary>A ship of the fleet takes the item out of every heat zone.</summary>
    public static EscapeStep Escape(ResourceId item) => new(item);

    /// <summary>The branches run at the same time; the step completes when every branch completes.</summary>
    public static StepDef All(params IReadOnlyList<Step>[] branches) => new AllStep(branches);

    /// <summary>The pay waits at a station until the players collect it (vanilla ReceiveRewards). With no pay it completes at once.</summary>
    public static Step CollectPay { get; } = CollectPayHandle();

    static Step CollectPayHandle()
    {
        var step = new Step { Id = "collect_pay", FullId = "hot_cargo/collect_pay", BuiltIn = true };
        step.Is(new CollectPayStep());
        return step;
    }
}
