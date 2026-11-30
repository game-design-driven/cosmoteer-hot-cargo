namespace HotCargo.Settle;

/// <summary>How a mission that the players leave behind settles (spec 2702). The integer values are saved.</summary>
public enum LeftKind
{
    /// <summary>No client faction: the mission only ends.</summary>
    None = 0,
    /// <summary>The goal is done and only the pay step is left: a later station of the client may pay part of it (spec 2704).</summary>
    Unpaid = 1,
    /// <summary>Somebody depended on the players' guns: later news, blame and lost standing (spec 2703).</summary>
    Guard = 2,
    /// <summary>Another client job: later news and a small loss of standing (spec 2703).</summary>
    Job = 3,
}

/// <summary>Pure rules of missions left behind (spec 2700 to 2719). No game types.</summary>
public static class SettleModel
{
    /// <summary>
    /// Spec 2700: a mission is behind when it needs at least one system and every system that it needs is behind the furthest step.
    /// The sectors are run map steps (band + 1); a null sector is a system off the run map, which is never behind.
    /// </summary>
    public static bool Behind(IReadOnlyCollection<int?> sectors, int step) => sectors.Count > 0 && sectors.All(s => s is { } v && v < step);

    /// <summary>Spec 2702: the kind, from what the mission still needs and whether it has a client faction.</summary>
    public static LeftKind Kind(bool hasFaction, bool onlyPayLeft, bool guards) =>
        !hasFaction ? LeftKind.None : onlyPayLeft ? LeftKind.Unpaid : guards ? LeftKind.Guard : LeftKind.Job;

    /// <summary>
    /// Spec 2705: the standing score, 0..1. Reputation share −1..1 maps to 0..1; heat 100 takes off heatWeight.
    /// </summary>
    public static float Score(float reputationShare, float heat, float heatWeight) =>
        Math.Clamp((Math.Clamp(reputationShare, -1f, 1f) + 1f) / 2f - heatWeight * Math.Clamp(heat, 0f, 100f) / 100f, 0f, 1f);

    /// <summary>Spec 2705: a value between min and max at this score.</summary>
    public static float Lerp(float min, float max, float score) => min + (max - min) * Math.Clamp(score, 0f, 1f);

    /// <summary>Spec 2705: the late pay, the reward × share, rounded to a multiple. Never below 0.</summary>
    public static int Pay(int reward, float share, int roundTo) =>
        roundTo <= 0 ? throw new ArgumentOutOfRangeException(nameof(roundTo)) : Math.Max(0, (int)MathF.Round(reward * share / roundTo) * roundTo);

    /// <summary>A whole percent, as the lines show it.</summary>
    public static int Percent(float chance) => (int)MathF.Round(chance * 100f);
}
