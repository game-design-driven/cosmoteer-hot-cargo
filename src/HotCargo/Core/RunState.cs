using Cosmoteer.Game;
using Halfling.Serialization;

namespace HotCargo.Core;

public enum RunResult { Running, Won, Lost }

/// <summary>Everything Hot Cargo saves in the career save, under the "HotCargo" path.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed partial class RunState
{
    [Serialize] public RunResult Result = RunResult.Running;
    [Serialize(Optional = true)] public string EndReason = "";
    /// <summary>False after a win. The career continues without pressure.</summary>
    [Serialize] public bool HeatEnabled = true;
    [Serialize] public float Heat;
    /// <summary>Spec 2230: recent paid heat cuts. Each adds 1; the count halves every Heat.HeatBuyHalfLifeMinutes of game time.</summary>
    [Serialize(Optional = true)] public float HeatBuys;
    /// <summary>Stages already started in the current system visit.</summary>
    [Serialize] public int StagesStarted;
    [Serialize] public double SecondsSinceStrikeWave;
    /// <summary>Number of distinct systems visited. The first system is 1.</summary>
    [Serialize] public int SectorIndex = 1;
    [Serialize] public HashSet<ObjectID> VisitedNodes = new();
    [Serialize] public Dictionary<ObjectID, float> NodeHeat = new();
    /// <summary>
    /// Spec 2250: target area markers of missions that ended while the players were in another system, by the system that holds them.
    /// The next arrival there removes them.
    /// </summary>
    [Serialize(Optional = true)] public Dictionary<ObjectID, HashSet<ObjectID>> EndedMarkers = new();
    /// <summary>
    /// Spec 2250: markers of any kind that their Hot Cargo owner dropped while the players were in another system (the escort's alone ring
    /// of a step that ended there), by the system that holds them. The next arrival there removes them.
    /// </summary>
    [Serialize(Optional = true)] public Dictionary<ObjectID, HashSet<ObjectID>> DroppedMarkers = new();
    /// <summary>Spec 2293: the shared map ring of each mission in progress that needs one (Missions/MissionMarkers), by mission ID.</summary>
    [Serialize(Optional = true)] public Dictionary<ObjectID, AreaRingState> AreaRings = new();
    /// <summary>Spec 2293: the game second (GameSeconds) of the next area ring update.</summary>
    [Serialize(Optional = true)] public double AreaRingsNext;
    /// <summary>Sim steps that failed (Errors.Guard), by place, with the game second (GameSeconds) at which each runs again.</summary>
    [Serialize(Optional = true)] public Dictionary<string, double> RestingSteps = new();
    /// <summary>Game time of the run, summed from simulation ticks across systems.</summary>
    [Serialize] public double GameSeconds;
    /// <summary>
    /// Tunables in effect. Saved so that multiplayer clients that join get the host's values with the save.
    /// Single player replaces them when tunables.rules changes.
    /// </summary>
    [NotInRunHash("TunablesHash is the hash of these values and is in the run hash")]
    [Serialize] public Tunables Tunables = new();
    [Serialize(Optional = true)] public string TunablesHash = "";
    /// <summary>Last fleet tech count seen in a tick. Shown in the overlay and used by the heat multiplier.</summary>
    [Serialize(Optional = true)] public int FleetTech;
    /// <summary>Elapsed game seconds of the loss timer (spec 12, 443). It counts only while the count is certain.</summary>
    [Serialize(Optional = true)] public double SecondsWithoutTech;
    /// <summary>Tech units that crew delivered to the Buyer, summed over all deliveries (spec 7).</summary>
    [Serialize(Optional = true)] public int DeliveredUnits;
    /// <summary>Run score (spec 7). Set at the win and updated by later Buyer deliveries.</summary>
    [Serialize(Optional = true)] public long Score;
    /// <summary>Spec 2590: the parts of Score, from the same breakdown (money, held units, the debt cut). They add up to Score.</summary>
    [Serialize(Optional = true)] public List<ScorePartState> ScoreParts = [];
    /// <summary>Spec 19: sum of every heat gain in the run. It never goes down.</summary>
    [Serialize(Optional = true)] public float Notoriety;
    /// <summary>Spec 19: highest low tier of a system that the players were in. It never goes down.</summary>
    [Serialize(Optional = true)] public int PeakTier = 1;
    /// <summary>True after the Buyer station spawned in this run (spec 1), so that a later RunSectorCount change spawns no second Buyer.</summary>
    [Serialize(Optional = true)] public bool BuyerSpawned;
    /// <summary>Multiplies the Buyer price (spec 7). Events lower it (an advance from the Buyer's agent); 1 means no change.</summary>
    [Serialize(Optional = true)] public float BuyerPriceMultiplier = 1f;
    /// <summary>Spec 330: the new-game enemy scaling setting, the enemy multiplier with 2 players. Set once at run start.</summary>
    [Serialize(Optional = true)] public float EnemyScale = Scaling.ScalingModel.DefaultSetting;
}

/// <summary>Spec 2590: one saved part of the score (Core.SumPart in the run state).</summary>
public sealed class ScorePartState
{
    [Serialize] public string Key = "";
    [Serialize(Optional = true)] public string? Arg;
    [Serialize] public long Value;

    public static ScorePartState From(SumPart p) => new() { Key = p.Key, Arg = p.Arg, Value = p.Value };
    public SumPart ToPart() => new(Key, Arg, Value);
}

/// <summary>Spec 2293: one shared map ring, and the system that holds it (object IDs belong to one system).</summary>
public sealed class AreaRingState
{
    [Serialize] public ObjectID Node;
    [Serialize] public ObjectID Ring;
}
