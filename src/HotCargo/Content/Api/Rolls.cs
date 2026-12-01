namespace HotCargo.Content;

/// <summary>Spec 2635: a roll: a chance, weighted outcomes for a hit, and outcomes for a miss.</summary>
public sealed class Roll : Handle<RollDef>
{
    internal override string Kind => "roll";
}

public sealed record RollDef
{
    public required Chance Chance { get; init; }
    /// <summary>On a hit, one outcome by weight.</summary>
    public IReadOnlyList<RollOutcome> Hit { get; init; } = [];
    /// <summary>On a miss, one outcome by weight.</summary>
    public IReadOnlyList<RollOutcome> Miss { get; init; } = [];
}

/// <summary>An outcome of a roll: a weight, a text that the players see, and effects.</summary>
public sealed record RollOutcome
{
    /// <summary>The weight among the outcomes of the same side. Null means 1.</summary>
    public Tuned<float>? Weight { get; init; }
    /// <summary>The line that the players see in the center of the screen and in the chat.</summary>
    public Text? Text { get; init; }
    public IReadOnlyList<Effect> Do { get; init; } = [];
}

/// <summary>Spec 2635: the chance of a roll.</summary>
public abstract record Chance
{
    /// <summary>A fixed chance from 0 to 1.</summary>
    public static Chance Fixed(Tuned<float> chance) => new FixedChance(chance);

    /// <summary>A chance that grows by <paramref name="perMinute"/> for each game minute since the offer, up to <paramref name="max"/>.</summary>
    public static Chance Grows(Tuned<float> start, Tuned<float> perMinute, Tuned<float> max) => new GrowingChance(start, perMinute, max);

    /// <summary>A chance that grows with the run's heat when the roll fires: <paramref name="start"/> plus <paramref name="perHeat"/> for each heat point.</summary>
    public static Chance ByHeat(Tuned<float> start, Tuned<float> perHeat) => new HeatChance(start, perHeat);
}

internal sealed record HeatChance(Tuned<float> Start, Tuned<float> PerHeat) : Chance;

internal sealed record FixedChance(Tuned<float> Value) : Chance;

internal sealed record GrowingChance(Tuned<float> Start, Tuned<float> PerMinute, Tuned<float> Max) : Chance;
