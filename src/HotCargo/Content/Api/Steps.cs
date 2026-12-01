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
    internal bool IsHidden { get; init; }
    internal Leave LeavePolicy { get; init; } = Leave.Pause;
    internal IReadOnlyList<Effect> OnEndEffects { get; init; } = [];

    /// <summary>The objective line.</summary>
    public StepDef Line(Text text) => this with { LineText = text };

    /// <summary>No line and no pay shown; the step waits until an outcome starts it (<see cref="Outcomes.Start"/>).</summary>
    public StepDef Hidden() => this with { IsHidden = true };

    /// <summary>What happens while the players are out of the step's system.</summary>
    public StepDef OnLeave(Leave policy) => this with { LeavePolicy = policy };

    /// <summary>A trigger row (spec 2635): the effects run when the step completes, at the place where it completes.</summary>
    public StepDef OnEnd(params Effect[] effects) => this with { OnEndEffects = effects };
}

/// <summary>Completes when a ship of the subject is within the radius of the place (spec 2632).</summary>
public sealed record ReachStep(Fleet Who, Spawn Place, int Radius) : StepDef;

/// <summary>
/// Completes when every ship of the spawn is a wreck, taken or gone (spec 2632). On a spawn of the offer it is the vanilla objective:
/// the game writes its line, its danger tier and its target area. The area is a marker spawn of the offer.
/// </summary>
public sealed record DefeatStep(Spawn Target, Spawn? Area) : StepDef;

/// <summary>Spec 2633: branches that run at the same time (vanilla AnyOrder). Each branch runs its steps in order.</summary>
public sealed record AllStep(IReadOnlyList<IReadOnlyList<Step>> Branches) : StepDef;

/// <summary>The vanilla pay step (spec 2627).</summary>
public sealed record CollectPayStep : StepDef;

/// <summary>Spec 2632: step factories.</summary>
public static class Steps
{
    public static StepDef Reach(Fleet who, Spawn place, int radius) => new ReachStep(who, place, radius);

    public static StepDef Defeat(Spawn target, Spawn? area = null) => new DefeatStep(target, area);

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
