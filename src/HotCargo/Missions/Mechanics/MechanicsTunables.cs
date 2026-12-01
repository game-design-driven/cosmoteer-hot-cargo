using Halfling.Serialization;

namespace HotCargo.Missions.Mechanics;

/// <summary>Numbers of the mechanics missions (spec 130 to 139). Rules values (part health, asteroid counts, rewards) are in mod/missions/mechanics.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class MechanicsTunables
{
    /// <summary>Spec 131: chance that a system offers each mission. MechanicsArea applies them to the spawner groups before a system generates.</summary>
    [Serialize(Optional = true)] public float DroneSiegeChance = 0.5f;
    [Serialize(Optional = true)] public float PrototypeChance = 0.5f;
    [Serialize(Optional = true)] public float SunMiningChance = 0.5f;
    [Serialize(Optional = true)] public float TowChance = 0.5f;
    [Serialize(Optional = true)] public float CaptureChance = 0.5f;
    [Serialize(Optional = true)] public float SurveyChance = 0.5f;
    [Serialize(Optional = true)] public float MiningGuardChance = 0.5f;
    [Serialize(Optional = true)] public float ListeningPostChance = 0.5f;
    /// <summary>Spec 1867: chance that a system offers a Mining Escort.</summary>
    [Serialize(Optional = true)] public float MiningEscortChance = 0.5f;

    /// <summary>Spec 1860 to 1867: Mining Escort.</summary>
    [Serialize(Optional = true)] public MiningEscortTunables MiningEscort = new();

    /// <summary>Spec 132: Drone Siege. Tier-1 to tier-3 drones, many of them, for five minutes.</summary>
    [Serialize(Optional = true)] public HoldOutTunables Siege = new()
    {
        Seconds = 300f, GuardRadius = 1500f, WaveSeconds = 35f, FirstWaveSeconds = 8f,
        ShipsBase = 2f, ShipsPerTier = 0.25f, MaxLiveShips = 10,
        ShipTierBase = 1f, ShipTierPerTier = 0.2f, ShipTierMax = 3, ShipTags = ["combat"],
    };

    /// <summary>Spec 137: Claim Jumpers. An Ore Tender mines its claim while raiders come for it.</summary>
    [Serialize(Optional = true)] public ClaimJumpersTunables ClaimJumpers = new();

    /// <summary>Spec 140: Listening Post. Four waves, one tier below the sector, from the base side.</summary>
    [Serialize(Optional = true)] public HoldOutTunables Scan = new()
    {
        Seconds = 180f, GuardRadius = 1500f, WaveSeconds = 45f, FirstWaveSeconds = 5f,
        ShipsBase = 1f, ShipsPerTier = 0.15f, MaxLiveShips = 6,
        ShipTierBase = -1f, ShipTierPerTier = 1f, ShipTierMax = 99, ShipTags = ["combat"],
    };

    /// <summary>Spec 140: the scan can start within this distance of the hostile base.</summary>
    [Serialize(Optional = true)] public float ScanRange = 3500f;
    /// <summary>Spec 140: each intensive scan adds this to the money factor, and the next wave gets extra ships and tiers.</summary>
    [Serialize(Optional = true)] public float IntensivePayBonus = 0.25f;
    [Serialize(Optional = true)] public float IntensiveExtraShips = 1f;
    [Serialize(Optional = true)] public float IntensiveExtraTier = 1f;
    [Serialize(Optional = true)] public int MaxIntensivePerWave = 2;

    /// <summary>Spec 1877: a delivered ship (a tow, a repossessed freighter, an escort, the miner) arrives when its hull is this close to the target hull.</summary>
    [Serialize(Optional = true)] public float DeliveryRadius = 800f;

    /// <summary>Spec 136: seconds that a ship with a working sensor must stay at each storm marker.</summary>
    [Serialize(Optional = true)] public float SurveyScanSeconds = 15f;

    /// <summary>Called by TunablesFile.Validate, so a bad file keeps the last valid values (spec 53).</summary>
    public static void Validate(MechanicsTunables t)
    {
        static void Require(bool ok, string what) { if (!ok) throw new InvalidDataException($"Mechanics.{what}"); }
        foreach (var (name, chance) in MechanicsArea.Kinds.Select(k => (k.Name, k.Chance(t))))
            Require(chance is >= 0f and <= 1f, $"chance of '{name}' must be 0 to 1");
        foreach (var (name, h) in new[] { ("Siege", t.Siege), ("Scan", t.Scan) })
        {
            Require(h.Seconds > 0f && h.GuardRadius > 0f && h.WaveSeconds > 0f && h.FirstWaveSeconds >= 0f, $"{name}: Seconds, GuardRadius and WaveSeconds must be above 0");
            Require(h.ShipsBase >= 0f && h.ShipsPerTier >= 0f && h.MaxLiveShips >= 0 && h.ShipTierMax >= 1, $"{name}: ship counts must not be negative and ShipTierMax must be 1 or more");
            Require(h.ShipTags.Length > 0, $"{name}.ShipTags must not be empty");
            Require(h.TargetFocus >= 0f, $"{name}.TargetFocus must not be negative");
        }
        Require(t.DeliveryRadius > 0f, "DeliveryRadius must be above 0");
        Require(t.ScanRange > 0f && t.IntensivePayBonus >= 0f && t.IntensiveExtraShips >= 0f && t.MaxIntensivePerWave >= 0, "ScanRange must be above 0 and the intensive scan values must not be negative");
        Require(t.SurveyScanSeconds > 0f, "SurveyScanSeconds must be above 0");
        var c = t.ClaimJumpers;
        Require(c.GuardRadius > 0f && c.OreGoal > 0 && c.CollectRadius > 0f && c.StepSeconds > 0f && c.EdgeGap >= 0f,
            "ClaimJumpers: GuardRadius, OreGoal, CollectRadius and StepSeconds must be above 0, EdgeGap not negative");
        Require(c.WaveShares.Length > 0 && c.WaveShares.All(s => s is >= 0f and < 1f), "ClaimJumpers.WaveShares must hold shares from 0 to below 1");
        Require(c.ShipsBase >= 0f && c.ShipsPerTier >= 0f && c.MaxLiveShips >= 0 && c.ShipTierMax >= 1 && c.ShipTags.Length > 0 && c.TargetFocus >= 0f,
            "ClaimJumpers: ship counts and TargetFocus must not be negative, ShipTierMax must be 1 or more, ShipTags must not be empty");
        Require(c.SpawnDistanceMin > 0f && c.SpawnDistanceMax >= c.SpawnDistanceMin, "ClaimJumpers: SpawnDistanceMax must be at least SpawnDistanceMin, both above 0");
        var m = t.MiningEscort;
        Require(m.SpawnDistanceMin >= 0f && m.SpawnDistanceMax >= m.SpawnDistanceMin, "MiningEscort: SpawnDistanceMax must be at least SpawnDistanceMin");
        Require(m.OreGoal > 0 && m.CollectRadius > 0f && m.StepSeconds > 0f && m.DockGap >= 0f && t.DeliveryRadius > m.DockGap,
            "MiningEscort: OreGoal, CollectRadius and StepSeconds must be above 0, and DeliveryRadius above DockGap");
        Require(m.WaveShares.Length > 0 && m.WaveShares.All(s => s is > 0f and < 1f), "MiningEscort.WaveShares must hold shares between 0 and 1");
        Require(m.ShipsBase >= 0f && m.ShipsPerTier >= 0f && m.MaxLiveShips >= 0 && m.ShipTierMax >= 1 && m.ShipTags.Length > 0,
            "MiningEscort: ship counts must not be negative, ShipTierMax must be 1 or more, ShipTags must not be empty");
    }
}

/// <summary>One hold-out mission profile (spec 132, 140). The clock runs only while a human ship is within GuardRadius of the target.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class HoldOutTunables
{
    /// <summary>Guarded seconds needed to complete the mission.</summary>
    [Serialize(Optional = true)] public float Seconds = 300f;
    /// <summary>Distance from the target within which a human ship keeps the clock running.</summary>
    [Serialize(Optional = true)] public float GuardRadius = 1500f;
    /// <summary>Guarded seconds between waves.</summary>
    [Serialize(Optional = true)] public float WaveSeconds = 40f;
    /// <summary>Guarded seconds before the first wave.</summary>
    [Serialize(Optional = true)] public float FirstWaveSeconds = 10f;
    /// <summary>Ships per wave = ShipsBase + ShipsPerTier × mission tier, rounded, capped so that live wave ships stay at MaxLiveShips or below.</summary>
    [Serialize(Optional = true)] public float ShipsBase = 2f;
    [Serialize(Optional = true)] public float ShipsPerTier;
    [Serialize(Optional = true)] public int MaxLiveShips = 8;
    /// <summary>Tier of each wave ship = ShipTierBase + ShipTierPerTier × mission tier, rounded, in 1..ShipTierMax.</summary>
    [Serialize(Optional = true)] public float ShipTierBase = 1f;
    [Serialize(Optional = true)] public float ShipTierPerTier;
    [Serialize(Optional = true)] public int ShipTierMax = 99;
    /// <summary>Built-in ship tags of the wave pool.</summary>
    [Serialize(Optional = true)] public string[] ShipTags = ["combat"];
    /// <summary>
    /// Wave ships value the target like a ship with this many times their own firepower, the convoy raider rule (spec 36,
    /// Missions.EscortRaiderFocus). So they go for the target, not for the guards. 0: vanilla targeting.
    /// </summary>
    [Serialize(Optional = true)] public float TargetFocus;
}

/// <summary>Mining Escort (spec 1860 to 1867): a miner fills its hold in an asteroid field while raiders come in waves.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class MiningEscortTunables
{
    /// <summary>The miner waits this far from the station center, in a random direction.</summary>
    [Serialize(Optional = true)] public float SpawnDistanceMin = 500f;
    [Serialize(Optional = true)] public float SpawnDistanceMax = 800f;
    /// <summary>The most ore the miner must bring back. A smaller hold sets a smaller goal. About 70 s of hyperium mining without help (spec 1870).</summary>
    [Serialize(Optional = true)] public int OreGoal = 35;
    /// <summary>The miner orders loose ore of its type within this distance of its hull to be collected, also ore that players drop.</summary>
    [Serialize(Optional = true)] public float CollectRadius = 1500f;
    /// <summary>Game seconds between two work steps of the miner (move order, salvage and collect orders).</summary>
    [Serialize(Optional = true)] public float StepSeconds = 0.5f;
    /// <summary>Shares of the goal at which a wave comes, one wave each.</summary>
    [Serialize(Optional = true)] public float[] WaveShares = [0.25f, 0.65f];
    /// <summary>Ships per wave = ShipsBase + ShipsPerTier × mission tier, rounded, capped so that live wave ships stay at MaxLiveShips or below.</summary>
    [Serialize(Optional = true)] public float ShipsBase = 1f;
    [Serialize(Optional = true)] public float ShipsPerTier = 0.15f;
    [Serialize(Optional = true)] public int MaxLiveShips = 5;
    /// <summary>Tier of each wave ship = ShipTierBase + ShipTierPerTier × mission tier, rounded, in 1..ShipTierMax.</summary>
    [Serialize(Optional = true)] public float ShipTierBase = -1f;
    [Serialize(Optional = true)] public float ShipTierPerTier = 1f;
    [Serialize(Optional = true)] public int ShipTierMax = 99;
    /// <summary>Built-in ship tags of the wave pool.</summary>
    [Serialize(Optional = true)] public string[] ShipTags = ["combat"];
    /// <summary>On the way back, the miner stops this far from the station's hull.</summary>
    [Serialize(Optional = true)] public float DockGap = 200f;
}

/// <summary>
/// Claim Jumpers (spec 137): an Ore Tender mines its claim in an asteroid field while a human ship is near, and raiders come in waves at
/// shares of the ore goal. The job is done when the goal is in the hold and every raider of the job is dead.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class ClaimJumpersTunables
{
    /// <summary>The barge works only while a ship of the players is within this distance of its hull.</summary>
    [Serialize(Optional = true)] public float GuardRadius = 1500f;
    /// <summary>
    /// The most ore that the barge must mine. A smaller hold sets a smaller goal (two bays: 80 hyperium or 40 iron). 60 hyperium is about
    /// 2 min of mining, 40 iron about 30 s (spec 1870 rates).
    /// </summary>
    [Serialize(Optional = true)] public int OreGoal = 60;
    /// <summary>Shares of the ore goal at which a raider wave comes, one wave each. 0 sends a wave as soon as the barge starts.</summary>
    [Serialize(Optional = true)] public float[] WaveShares = [0.05f, 0.4f, 0.75f];
    /// <summary>The barge waits this far outside the edge of its field until a ship of the players comes.</summary>
    [Serialize(Optional = true)] public float EdgeGap = 300f;
    /// <summary>The barge collects loose ore of its type within this distance of its hull, also ore that players drop.</summary>
    [Serialize(Optional = true)] public float CollectRadius = 1500f;
    /// <summary>Game seconds between two work steps of the barge (move, salvage and collect orders).</summary>
    [Serialize(Optional = true)] public float StepSeconds = 0.5f;
    /// <summary>Ships per wave = ShipsBase + ShipsPerTier × mission tier, rounded, capped so that live wave ships stay at MaxLiveShips or below.</summary>
    [Serialize(Optional = true)] public float ShipsBase = 1f;
    [Serialize(Optional = true)] public float ShipsPerTier = 0.15f;
    [Serialize(Optional = true)] public int MaxLiveShips = 5;
    /// <summary>Tier of each wave ship = ShipTierBase + ShipTierPerTier × mission tier, rounded, in 1..ShipTierMax.</summary>
    [Serialize(Optional = true)] public float ShipTierBase = -1f;
    [Serialize(Optional = true)] public float ShipTierPerTier = 1f;
    [Serialize(Optional = true)] public int ShipTierMax = 99;
    /// <summary>Built-in ship tags of the wave pool.</summary>
    [Serialize(Optional = true)] public string[] ShipTags = ["combat"];
    /// <summary>
    /// Wave ships jump in this far from the barge, inside the radar of a small raider (about 1,800), so the barge is the first ship
    /// that they see. Farther out a raider locked on to any other ship in its radar first and kept it (PC runs, 2026-12-01).
    /// </summary>
    [Serialize(Optional = true)] public float SpawnDistanceMin = 1200f;
    [Serialize(Optional = true)] public float SpawnDistanceMax = 1600f;
    /// <summary>
    /// Wave ships value the barge like a ship with this many times their own firepower, the convoy raider rule (spec 36). So they go for
    /// the barge, not for the guards. 0: vanilla targeting.
    /// </summary>
    [Serialize(Optional = true)] public float TargetFocus = 20f;
}
