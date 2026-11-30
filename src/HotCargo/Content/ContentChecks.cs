using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2660, 2661: reads the facts of loaded content for <see cref="ContentCheckModel"/>. It calls the tunables selectors with the
/// default tunables, so a chance or a weight that is wrong at the defaults is an error before any run.
/// </summary>
internal static class ContentChecks
{
    internal static List<CheckProblem> Check(IReadOnlyList<Handle> handles)
    {
        var defaults = new Tunables();
        var unbound = new List<string>();
        void Use(Handle h, string where)
        {
            if (h.Id is null && !h.BuiltIn) unbound.Add($"{where}: a {h.Kind}");
        }

        var missions = new List<MissionFact>();
        foreach (var mission in handles.OfType<Mission>())
        {
            if (mission.Definition is not { } def) continue;
            string where = mission.Name;
            foreach (var s in def.Spawns) Use(s, where);
            var chances = new List<(string, float)>();
            var weights = new List<(string, float)>();
            bool pays = false;
            var steps = new List<StepFact>();
            foreach (var step in def.Steps)
            {
                Use(step, where);
                var sd = step.Definition;
                var reads = new List<string>();
                var spawns = new List<string>();
                var starts = new List<string>();
                switch (sd)
                {
                    case ReachStep r: Use(r.Place, where); reads.Add(r.Place.Name); break;
                    case DefeatStep d: Use(d.Target, where); reads.Add(d.Target.Name); break;
                }
                var rolls = new Stack<Roll>();
                var seen = new HashSet<Roll>();
                if (sd?.ArriveRoll is { } first) rolls.Push(first);
                while (rolls.TryPop(out var roll))
                {
                    Use(roll, where);
                    if (!seen.Add(roll) || roll.Definition is not { } rd) continue;
                    chances.Add((roll.Name, ChanceAtDefaults(rd.Chance, defaults)));
                    foreach (var o in rd.Hit.Concat(rd.Miss))
                    {
                        if (o.Weight is { } w) weights.Add((roll.Name, w(defaults)));
                        foreach (var e in o.Do)
                            switch (e)
                            {
                                case SpawnEffect sp: Use(sp.Spawn, where); spawns.Add(sp.Spawn.Name); break;
                                case StartEffect st: Use(st.Step, where); starts.Add(st.Step.Name); break;
                                case RollEffect re: rolls.Push(re.Roll); break;
                                case PayEffect: pays = true; break;
                            }
                    }
                }
                steps.Add(new StepFact(step.Name, sd?.IsHidden == true, sd is CollectPayStep, reads, spawns, starts, sd?.LineText?.MaxLength ?? 0));
            }
            missions.Add(new MissionFact(where, def.Title, def.Text.MaxLength, [.. def.Spawns.Select(s => s.Name)], steps, pays, chances, weights));
        }
        var facts = handles.Select(h => new HandleFact(h.Name, h.Kind, h.Definitions, h.BuiltIn)).ToList();
        return ContentCheckModel.Check(facts, missions, unbound);
    }

    static float ChanceAtDefaults(Chance chance, Tunables t) => chance switch
    {
        FixedChance f => f.Value(t),
        GrowingChance g => Math.Max(g.Start(t), g.Max(t)),
        _ => throw new InvalidOperationException($"unknown chance {chance.GetType().Name}"),
    };
}
