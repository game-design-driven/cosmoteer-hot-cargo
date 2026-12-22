using HotCargo.Chains;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2661: reads the ways between pages, choices, options, missions, chains and stages for <see cref="ContentReachModel"/>, and reports
/// each one that a default run (<see cref="JourneyTunables.RunSectorCount"/> sectors) can never reach.
/// </summary>
internal static class ContentReach
{
    static readonly SectorGate Open = new();

    internal static List<CheckProblem> Check(IReadOnlyList<Handle> handles, int sectors)
    {
        var ways = new Dictionary<Handle, List<ReachEdge>>(ReferenceEqualityComparer.Instance);
        // Choices, options and stage results are no handles: they have one way each, from what holds them.
        var parts = new List<(Handle Owner, ReachItem Item)>();
        void Way(Handle? to, string? from, SectorGate? gate = null, int after = 0, bool later = false)
        {
            if (to is null) return;
            if (!ways.TryGetValue(to, out var list)) ways[to] = list = [];
            list.Add(new ReachEdge(from, gate ?? Open, after, later));
        }
        string Part(Handle owner, string name, string from, SectorGate gate, IReadOnlyList<Outcome> outcomes)
        {
            string key = $"{Key(owner)} {name}";
            parts.Add((owner, new ReachItem(key, [new(from, gate)], [.. outcomes.SelectMany(o => o.SetFlags).Select(f => f.Name)])));
            foreach (var o in outcomes)
            {
                Way(o.Next, key);
                Way(o.Mission, key);
            }
            return key;
        }

        // The choices by the page result that they give (a chain row reads it).
        var gives = new List<(PageResult Result, string Choice)>();
        foreach (var page in handles.OfType<Page>())
        {
            if (page.Definition is not { } def) continue;
            if (def.Trigger != Events.EventTrigger.None) Way(page, null, Gate(def.Need));
            // The runtime reads the need of a page only on its own trigger.
            if (def.Slot is not null) Way(page, null);
            foreach (var (choice, i) in def.Choices.Select((c, i) => (c, i)))
            {
                string key = Part(page, $"choice {i + 1}", Key(page), Gate(choice.Need), choice.Outcomes);
                gives.AddRange(choice.Outcomes.Where(o => o.Result is not null).Select(o => (o.Result!, key)));
            }
            foreach (var (option, i) in def.Options.Select((o, i) => (o, i)))
                Part(page, $"option {i + 1}", Key(page), Gate(option.Need), [.. new[] { option.Effect, option.Once, option.Risk }.OfType<Outcome>()]);
        }
        foreach (var mission in handles.OfType<Mission>())
        {
            if (mission.Definition is not { } def) continue;
            if (def.Offer is BoardOffer or FromOutcomeOffer { Slot: not null }) Way(mission, null);
            // Every step can run in any later sector: a hand-over contact opens its page.
            foreach (var step in new StepTree(def.Steps, StepTree.WithChildren(def.Spawns)).Flatten())
                if (step.Step.Definition is HandOverStep { Page: { } page }) Way(page, Key(mission), later: true);
        }
        foreach (var chain in handles.OfType<Chain>())
        {
            if (chain.Definition is not { } def) continue;
            Way(chain, null, new() { MinSector = def.MinSector, MaxSector = def.MaxSector });
            Way(def.Stages.FirstOrDefault(), Key(chain));
        }
        foreach (var stage in handles.OfType<Stage>())
        {
            if (stage.Definition is not { } def) continue;
            Way(def.Page, Key(stage));
            Way(def.Mission, Key(stage));
            foreach (var (row, i) in def.Rows.Select((r, i) => (r, i)))
            {
                Outcome[] effects = row.Effects is { } e ? [e] : [];
                // A page result comes from the choices that give it, a mission result in any later sector.
                var from = row.OnPage is { } wanted ? [.. gives.Where(g => ReferenceEquals(g.Result, wanted)).Select(g => g.Choice)] : new List<string> { Key(stage) };
                string key = $"{Key(stage)} result {i + 1}";
                parts.Add((stage, new ReachItem(key, [.. from.Select(f => new ReachEdge(f, Open, 0, row.OnPage is null))],
                    [.. effects.SelectMany(o => o.SetFlags).Select(f => f.Name)])));
                foreach (var o in effects)
                {
                    Way(o.Next, key);
                    Way(o.Mission, key);
                }
                // Where the next stage starts: at a station of this system, on a return to it, or on the first visit to a later system.
                if (row.Next?.Definition is { } next)
                    Way(row.Next, key, after: next.Where switch { StageWhere.Return => 1, StageWhere.Arrival => next.AfterSectors, _ => 0 }, later: true);
            }
        }

        var items = handles.Where(h => h is Page or Mission or Chain or Stage).Where(h => h.DefinitionObject is not null).ToList();
        var lost = ContentReachModel.Unreachable([.. items.Select(h => new ReachItem(Key(h), ways.GetValueOrDefault(h) ?? [], [])), .. parts.Select(p => p.Item)], sectors);
        // A choice, an option or a result of something out of reach needs no line of its own.
        var lostNames = lost.Select(l => l.Name).ToHashSet(StringComparer.Ordinal);
        var covered = parts.Where(p => lostNames.Contains(Key(p.Owner))).Select(p => p.Item.Name).ToHashSet(StringComparer.Ordinal);
        return [.. lost.Where(l => !covered.Contains(l.Name)).Select(l => new CheckProblem(CheckSeverity.Error, l.Name,
            $"a run of {sectors} sectors (Journey.RunSectorCount) never reaches it: {l.Why}"))];
    }

    /// <summary>A page and a chain can have the same ID, so the kind is part of the name.</summary>
    static string Key(Handle h) => $"{h.Kind} {h.Name}";

    static SectorGate Gate(Need? need) => need is null ? Open : new()
    {
        MinSector = need.MinSector,
        MaxSector = need.MaxSector,
        MinSectorsLeft = need.MinSectorsLeft,
        MaxSectorsLeft = need.MaxSectorsLeft,
        Flags = [.. need.Flags.Select(f => (f.Name, 0)), .. need.FlagAges.Select(a => (a.Flag.Name, a.MinSectors))],
    };
}
