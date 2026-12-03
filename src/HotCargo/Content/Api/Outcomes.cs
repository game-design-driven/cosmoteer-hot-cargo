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

    /// <summary>
    /// Spec 2630: the step runs next, after the step whose outcome this is. It is not in the mission's step list: the binding places it
    /// right after that step, and it shows no line and no pay until an outcome starts it. If no outcome starts it, the track passes it.
    /// </summary>
    public static Effect Then(Step step) => new ThenEffect(step);

    /// <summary>Adds pay to the mission. It waits at a station (spec 2627).</summary>
    public static Effect Pay(params PayDef[] pay) => new PayEffect(pay);

    /// <summary>Runs another roll.</summary>
    public static Effect Roll(Roll roll) => new RollEffect(roll);

    /// <summary>
    /// Spec 2678: a reward as a real hull: a hulk of the kind, with its hold cargo and its messages, at the place, clear of the nearest
    /// human ship. The later effects of the outcome happen beside it.
    /// </summary>
    // Limit: the hulk kind's rules hold the cargo. Revisit when hulks are content (spec 2697, batch 3b): then content sizes the cargo.
    public static Effect SpawnLoot(HulkId hulk) => new LootEffect(hulk);

    /// <summary>A crate of tech units floats at the place. Loose, so it never counts as the players' tech in a junk hull (spec 1547).</summary>
    public static Effect TechCrate(Tuned<int> units) => new TechCrateEffect(units);

    /// <summary>
    /// Spawns a spawn around the place of the effect: its root lies at the distance in a direction from the mission's own random stream,
    /// and the spawn places from there (a wave that comes from outside a place, spec 222).
    /// </summary>
    public static Effect SpawnAround(Spawn spawn, Tuned<float> distance) => new SpawnAroundEffect(spawn, distance);

    /// <summary>
    /// Spawns a spawn ahead of the place of the effect, the distance along its heading, but never past where it heads (an ambush ahead of
    /// an escort, requirement 1889). Only a row with a heading (AtShare) has it.
    /// </summary>
    public static Effect SpawnAhead(Spawn spawn, Tuned<float> distance) => new SpawnAheadEffect(spawn, distance);

    /// <summary>A line that the players see in the center of the screen and in the chat.</summary>
    public static Effect Say(Text text) => new SayEffect(text, SayKind.Center);

    /// <summary>A line in the chat only.</summary>
    public static Effect Chat(Text text) => new SayEffect(text, SayKind.Chat);

    /// <summary>A warning: a line in the chat and a red banner at the top of the screen.</summary>
    public static Effect Alert(Text text) => new SayEffect(text, SayKind.Alert);

    /// <summary>The wanted alert sound: the players read what follows as a setup, not as chance (spec 40). Sound only, on each machine.</summary>
    public static Effect Alarm() => new AlarmEffect();

    /// <summary>Spec 2501: the run remembers an act with the first ship of the spawn, for a callback (spec 72).</summary>
    public static Effect Remember(Events.MemoryKind kind, Spawn ship) => new RememberEffect(kind, ship);
}

internal sealed record EndEffect(Result Result, bool Pay) : Effect;
/// <summary>An effect that spawns a spawn; the kind says where.</summary>
internal abstract record SpawnsEffect(Spawn Spawn) : Effect;
internal sealed record SpawnEffect(Spawn Spawn) : SpawnsEffect(Spawn);
internal sealed record ThenEffect(Step Step) : Effect;
internal sealed record PayEffect(IReadOnlyList<PayDef> Pay) : Effect;
internal sealed record RollEffect(Roll Roll) : Effect;
internal sealed record LootEffect(HulkId Hulk) : Effect;
internal sealed record TechCrateEffect(Tuned<int> Units) : Effect;
internal sealed record AlarmEffect : Effect;
internal sealed record RememberEffect(Events.MemoryKind Kind, Spawn Ship) : Effect;
internal sealed record SpawnAroundEffect(Spawn Spawn, Tuned<float> Distance) : SpawnsEffect(Spawn);
internal sealed record SpawnAheadEffect(Spawn Spawn, Tuned<float> Distance) : SpawnsEffect(Spawn);
/// <summary>Where a <see cref="SayEffect"/> shows its line.</summary>
internal enum SayKind { Center, Chat, Alert }

internal sealed record SayEffect(Text Text, SayKind Kind) : Effect;

/// <summary>Spec 2627: pay from the vanilla tier tables with the mod's reward factors.</summary>
public abstract record PayDef;

/// <summary>Spec 2627: pay factories.</summary>
public static class Pay
{
    /// <summary>A standard mission's money at the mission's tier, times the factor, rounded to a multiple of <paramref name="round"/>.</summary>
    public static PayDef StandardMoney(Tuned<float> factor, int round = 500) => new MoneyPay(factor, round);

    /// <summary>A standard mission's fame at the mission's tier, times the factor.</summary>
    public static PayDef StandardFame(float factor) => new FamePay(_ => factor);

    /// <summary>A standard mission's fame times a tunable factor.</summary>
    public static PayDef StandardFame(Tuned<float> factor) => new FamePay(factor);

    /// <summary>Spec 36: convoy cover, a heat change of Missions.EscortHeatChange when the players collect the pay.</summary>
    public static PayDef EscortCover() => new EscortCoverPay();

    /// <summary>A standard mission's reputation with the client faction at the mission's tier, times the factor (spec 2627).</summary>
    public static PayDef StandardReputation(float factor) => new ReputationPay(factor);
}

internal sealed record MoneyPay(Tuned<float> Factor, int Round) : PayDef;
internal sealed record ReputationPay(float Factor) : PayDef;
internal sealed record EscortCoverPay : PayDef;
internal sealed record FamePay(Tuned<float> Factor) : PayDef;
