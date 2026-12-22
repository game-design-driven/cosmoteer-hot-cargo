namespace HotCargo.Content;

/// <summary>Spec 2661: the conditions on the sector that a trigger, a choice, an option or a chain has. Flags: each flag and its smallest age in sectors.</summary>
public sealed record SectorGate
{
    public int MinSector { get; init; }
    /// <summary>0: no limit.</summary>
    public int MaxSector { get; init; }
    public int MinSectorsLeft { get; init; }
    /// <summary>-1: no limit.</summary>
    public int MaxSectorsLeft { get; init; } = -1;
    public IReadOnlyList<(string Flag, int Age)> Flags { get; init; } = [];
}

/// <summary>One way to get to a piece of content. From: the item before it; null is the run itself.</summary>
/// <param name="After">How many sectors after the item before it.</param>
/// <param name="Later">True: also in any later sector (a chain stage waits for the players). False: at once.</param>
public sealed record ReachEdge(string? From, SectorGate Gate, int After = 0, bool Later = false);

/// <summary>A page, choice, option, chain, stage or stage result: the ways to it (one is enough) and the run flags that it sets.</summary>
public sealed record ReachItem(string Name, IReadOnlyList<ReachEdge> Ways, IReadOnlyList<string> SetsFlags);

/// <summary>
/// Spec 2661: which content a run of a fixed number of sectors can reach. Pure. It keeps only what the sector number and the run flags
/// decide, and it takes the best case for the rest (heat, tech, money, a cleared flag), so what it reports is really out of reach.
/// </summary>
public static class ContentReachModel
{
    /// <summary>The items that no sector of the run can reach, each with the reason.</summary>
    public static List<(string Name, string Why)> Unreachable(IReadOnlyList<ReachItem> items, int sectors)
    {
        var at = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
        foreach (var item in items) at[item.Name] = [];
        var flagAt = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
        // The sets only grow, so this ends.
        for (bool grew = true; grew;)
        {
            grew = false;
            foreach (var item in items)
                foreach (int sector in item.Ways.SelectMany(w => Before(w).Where(s => Open(w.Gate, s))).ToList())
                {
                    if (!at[item.Name].Add(sector)) continue;
                    grew = true;
                    foreach (string flag in item.SetsFlags)
                    {
                        if (!flagAt.TryGetValue(flag, out var set)) flagAt[flag] = set = [];
                        set.Add(sector);
                    }
                }
        }
        return [.. items.Where(i => at[i.Name].Count == 0).Select(i => (i.Name, Why(i)))];

        // The sectors in which the item before the way lets it start, before its own gate.
        IEnumerable<int> Before(ReachEdge way) => Enumerable.Range(1, sectors).Where(s => way.From is null
            || at[way.From].Any(from => way.Later ? s >= from + way.After : s == from + way.After));

        bool Open(SectorGate gate, int sector) =>
            sector >= gate.MinSector && (gate.MaxSector <= 0 || sector <= gate.MaxSector)
            && sectors - sector >= gate.MinSectorsLeft && (gate.MaxSectorsLeft < 0 || sectors - sector <= gate.MaxSectorsLeft)
            && gate.Flags.All(f => flagAt.TryGetValue(f.Flag, out var set) && set.Min + f.Age <= sector);

        string Why(ReachItem item)
        {
            if (item.Ways.Count == 0) return "nothing opens it";
            if (item.Ways.Where(w => Before(w).Any()).Select(w => w.Gate).FirstOrDefault() is not { } gate)
                return item.Ways.FirstOrDefault(w => at[w.From!].Count > 0) is { } late
                    ? $"it comes {late.After} sectors after {late.From}, which starts in sector {at[late.From!].Min} at the earliest"
                    : $"{string.Join(", ", item.Ways.Select(w => w.From).Distinct())} is out of reach";
            var parts = new List<string>();
            if (gate.MinSector > 0) parts.Add($"MinSector {gate.MinSector}");
            if (gate.MaxSector > 0) parts.Add($"MaxSector {gate.MaxSector}");
            if (gate.MinSectorsLeft > 0) parts.Add($"MinSectorsLeft {gate.MinSectorsLeft}");
            if (gate.MaxSectorsLeft >= 0) parts.Add($"MaxSectorsLeft {gate.MaxSectorsLeft}");
            foreach (var (flag, age) in gate.Flags)
                parts.Add(!flagAt.TryGetValue(flag, out var set) ? $"the flag {flag}, which nothing in reach sets"
                    : age > 0 ? $"the flag {flag} at the age {age}, which is set in sector {set.Min} at the earliest" : $"the flag {flag}");
            return $"no sector fits {string.Join(" and ", parts)}";
        }
    }
}
