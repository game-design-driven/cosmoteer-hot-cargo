namespace HotCargo.Content;

/// <summary>Pure rules of the content runtime (spec 2635). No game types; the unit tests call them.</summary>
public static class ContentRuntimeModel
{
    /// <summary>A chance that grows from <paramref name="start"/> by <paramref name="perMinute"/> per game minute, clamped to 0 and to <paramref name="max"/>.</summary>
    public static float Growing(double secondsSinceOffer, float start, float perMinute, float max) =>
        Math.Clamp(start + perMinute * (float)(Math.Max(0, secondsSinceOffer) / 60.0), 0f, Math.Clamp(max, 0f, 1f));

    /// <summary>A chance as a whole percent, as the lines show it.</summary>
    public static int Percent(float chance) => (int)MathF.Round(Math.Clamp(chance, 0f, 1f) * 100f);

    /// <summary>The index picked by a roll in [0, 1) over weights, or -1 when no weight is above 0. Negative weights count as 0.</summary>
    public static int Pick(IReadOnlyList<float> weights, float roll)
    {
        float total = weights.Sum(w => Math.Max(0f, w));
        if (total <= 0f) return -1;
        float at = roll * total;
        for (int i = 0; i < weights.Count; i++)
        {
            float w = Math.Max(0f, weights[i]);
            if (at < w) return i;
            at -= w;
        }
        // Rounding at the top end: the last outcome with a weight.
        for (int i = weights.Count - 1; i >= 0; i--) if (weights[i] > 0f) return i;
        return -1;
    }

    /// <summary>FNV-1a over the characters: the same on every machine and run (string.GetHashCode is not).</summary>
    public static ulong StableHash(string s)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in s) h = (h ^ c) * 1099511628211UL;
        return h;
    }

    public const string MetatypePrefix = "hc_c_";

    /// <summary>The metatype ID of a content mission (spec 2619): <c>hc_c_&lt;id&gt;</c> for Hot Cargo's own content, else with the mod ID.</summary>
    public static string MetatypeId(string mod, string id, bool own) =>
        MetatypePrefix + string.Concat((own ? id : mod + "_" + id).Select(c => char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_'));

    /// <summary>
    /// Spec 2442: where a convoy enters and leaves a pass of the belt: <paramref name="runLength"/> from the pass center, entry on the far side
    /// from the system center (0, 0), exit on the near side.
    /// </summary>
    public static (System.Numerics.Vector2 Entry, System.Numerics.Vector2 Exit) PassRun(System.Numerics.Vector2 passCenter, float runLength)
    {
        if (runLength <= 0f) throw new ArgumentOutOfRangeException(nameof(runLength), runLength, "must be above 0");
        var outward = passCenter == System.Numerics.Vector2.Zero ? System.Numerics.Vector2.UnitX : System.Numerics.Vector2.Normalize(passCenter);
        return (passCenter + outward * runLength, passCenter - outward * runLength);
    }
}
