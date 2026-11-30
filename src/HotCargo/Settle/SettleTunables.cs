using Halfling.Serialization;

namespace HotCargo.Settle;

/// <summary>Missions left behind (spec 2700 to 2719).</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class SettleTunables
{
    /// <summary>Spec 2700: missions of a past sector of the run map end as abandoned when the players move on. Off: they stay in the log.</summary>
    [Serialize(Optional = true)] public bool Enabled = true;
    /// <summary>Spec 2703: game seconds after the abandon until the news of a guard job or another client job comes.</summary>
    [Serialize(Optional = true)] public float NewsDelaySeconds = 120f;
    /// <summary>Spec 2703: reputation that the client of a guard job left behind takes away, in standard mission reputation at the sector tier.</summary>
    [Serialize(Optional = true)] public float GuardReputation = 1f;
    /// <summary>
    /// Spec 2703: reputation that the enemy of that client gives, in the same units. The corporate ally and the corporate rival (spec 640)
    /// are each other's enemy. 0 turns it off.
    /// </summary>
    [Serialize(Optional = true)] public float GuardEnemyReputation = 0.5f;
    /// <summary>Spec 2703: reputation that the client of another job left behind takes away, in standard mission reputation at the sector tier.</summary>
    [Serialize(Optional = true)] public float JobReputation = 0.25f;
    /// <summary>Spec 2705: late pay chance at the lowest standing score.</summary>
    [Serialize(Optional = true)] public float LatePayChanceMin = 0.65f;
    /// <summary>Spec 2705: late pay chance at the highest standing score.</summary>
    [Serialize(Optional = true)] public float LatePayChanceMax = 0.85f;
    /// <summary>Spec 2705: share of the reward that a late pay gives at the lowest standing score.</summary>
    [Serialize(Optional = true)] public float LatePayShareMin = 0.5f;
    /// <summary>Spec 2705: share of the reward that a late pay gives at the highest standing score.</summary>
    [Serialize(Optional = true)] public float LatePayShareMax = 0.8f;
    /// <summary>Spec 2705: the standing score drops by this at heat 100 (in a straight line from heat 0). A hot crew is a risk to pay.</summary>
    [Serialize(Optional = true)] public float LatePayHeatWeight = 0.25f;
    /// <summary>Spec 2704: a human ship this close to a station of the client (center to center) brings the late pay roll.</summary>
    [Serialize(Optional = true)] public float LatePayRange = 3000f;
    /// <summary>Spec 2705: late pay is rounded to a multiple of this.</summary>
    [Serialize(Optional = true)] public int LatePayRoundTo = 500;

    public void Validate(Action<bool, string> require)
    {
        require(NewsDelaySeconds >= 0 && LatePayRange > 0 && LatePayRoundTo > 0, "Settle.NewsDelaySeconds must not be negative, LatePayRange and LatePayRoundTo above 0");
        require(GuardReputation >= 0 && GuardEnemyReputation >= 0 && JobReputation >= 0, "Settle reputation values must not be negative");
        require(LatePayChanceMin is >= 0 and <= 1 && LatePayChanceMax is >= 0 and <= 1 && LatePayChanceMin <= LatePayChanceMax,
            "Settle.LatePayChanceMin and Max must be 0 to 1, Min not above Max");
        require(LatePayShareMin is >= 0 and <= 1 && LatePayShareMax is >= 0 and <= 1 && LatePayShareMin <= LatePayShareMax,
            "Settle.LatePayShareMin and Max must be 0 to 1, Min not above Max");
        require(LatePayHeatWeight is >= 0 and <= 1, "Settle.LatePayHeatWeight must be 0 to 1");
    }
}
