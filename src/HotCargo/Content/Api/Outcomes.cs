namespace HotCargo.Content;

/// <summary>Spec 2623: one effect of an outcome.</summary>
public abstract record Effect;

/// <summary>Spec 2623: effect factories.</summary>
public static class Outcomes
{
    /// <summary>Ends the mission. With pay false, the mission drops its pay (spec 2627).</summary>
    public static Effect End(Result result, bool pay) => new EndEffect(result, pay);

    /// <summary>Spawns a spawn now.</summary>
    public static Effect Spawn(Spawn spawn) => new SpawnEffect(spawn);

    /// <summary>Starts a hidden step (spec 2630).</summary>
    public static Effect Start(Step step) => new StartEffect(step);

    /// <summary>Adds pay to the mission. It waits at a station (spec 2627).</summary>
    public static Effect Pay(params PayDef[] pay) => new PayEffect(pay);

    /// <summary>Runs another roll.</summary>
    public static Effect Roll(Roll roll) => new RollEffect(roll);

    /// <summary>Tech units into the vaults of the human ship nearest to the place; what finds no room floats next to it.</summary>
    public static Effect Tech(Tuned<int> units) => new TechEffect(units);

    /// <summary>The wanted alert sound: the players read what follows as a setup, not as chance (spec 40). Sound only, on each machine.</summary>
    public static Effect Alarm() => new AlarmEffect();
}

internal sealed record EndEffect(Result Result, bool Pay) : Effect;
internal sealed record SpawnEffect(Spawn Spawn) : Effect;
internal sealed record StartEffect(Step Step) : Effect;
internal sealed record PayEffect(IReadOnlyList<PayDef> Pay) : Effect;
internal sealed record RollEffect(Roll Roll) : Effect;
internal sealed record TechEffect(Tuned<int> Units) : Effect;
internal sealed record AlarmEffect : Effect;

/// <summary>Spec 2627: pay from the vanilla tier tables with the mod's reward factors.</summary>
public abstract record PayDef;

/// <summary>Spec 2627: pay factories.</summary>
public static class Pay
{
    /// <summary>A standard mission's money at the mission's tier, times the factor, rounded to 500.</summary>
    public static PayDef StandardMoney(Tuned<float> factor) => new MoneyPay(factor);

    /// <summary>A standard mission's fame at the mission's tier, times the factor.</summary>
    public static PayDef StandardFame(float factor) => new FamePay(_ => factor);

    /// <summary>A standard mission's fame times a tunable factor.</summary>
    public static PayDef StandardFame(Tuned<float> factor) => new FamePay(factor);
}

internal sealed record MoneyPay(Tuned<float> Factor) : PayDef;
internal sealed record FamePay(Tuned<float> Factor) : PayDef;
