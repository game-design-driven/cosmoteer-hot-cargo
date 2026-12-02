using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2660, 2661: reads the facts of loaded content for <see cref="ContentCheckModel"/>. It calls the tunables selectors with the
/// default tunables, so a chance or a weight that is wrong at the defaults is an error before any run.
/// </summary>
internal static class ContentChecks
{
    internal static List<CheckProblem> Check(IReadOnlyList<Handle> handles, IReadOnlyDictionary<Type, IReadOnlySet<string>> knownIds)
    {
        var defaults = new Tunables();
        var unbound = new List<string>();
        void Use(Handle h, string where)
        {
            if (h.Id is null && !h.BuiltIn) unbound.Add($"{where}: a {h.Kind}");
        }

        var missions = new List<MissionFact>();
        var direct = new List<CheckProblem>();
        foreach (var mission in handles.OfType<Mission>())
        {
            if (mission.Definition is not { } def) continue;
            string where = mission.Name;
            foreach (var s in StepTree.WithChildren(def.Spawns)) Use(s, where);
            if (def.Risk is { } risk) Use(risk, where);
            foreach (var step in AllSteps(def.Steps)) Use(step, where);
            var tree = new StepTree(def.Steps, StepTree.WithChildren(def.Spawns));
            // Spec 2630: a step that an outcome starts is placed by the binding; it is not in the list too, and it runs once.
            foreach (var listed in AllSteps(def.Steps).Where(tree.ThenSteps.Contains))
                direct.Add(new CheckProblem(CheckSeverity.Error, listed.Name, "the step is in the step list and an outcome starts it (Outcomes.Then): remove it from the list"));
            foreach (var (step, message) in tree.Problems) direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, message));
            var chances = new List<(string, float)>();
            var weights = new List<(string, float)>();
            bool pays = false;
            var steps = new List<StepFact>();
            var rollsOfMission = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (step, track) in tree.Flatten())
            {
                var sd = step.Definition;
                var reads = new List<string>();
                var spawns = new List<string>();
                foreach (var read in sd?.Reads ?? [])
                {
                    Use(read, where);
                    reads.Add(read.Name);
                }
                bool ends = false;
                var effects = new Stack<Effect>(sd?.AllEffects ?? []);
                // Spec 2635: only a row with a heading (AtShare) has the place ahead.
                if (sd is not null && sd.OnEndEffects.Concat(sd.Rows.Where(r => r is not AtShareRow).SelectMany(r => r.Effects)).OfType<SpawnAheadEffect>().Any())
                    direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "Outcomes.SpawnAhead needs the heading of an AtShare row"));
                var seen = new HashSet<Roll>();
                while (effects.TryPop(out var e))
                    switch (e)
                    {
                        case SpawnsEffect { Spawn: var spawned }:
                            Use(spawned, where);
                            spawns.Add(spawned.Name);
                            // The runtime keeps the ships of an outcome spawn; markers and children of one have no state yet.
                            if (spawned.Definition is not (ShipsSpawn { Children.Count: 0 } or WaveSpawn { Children.Count: 0 } or LegacySpawn or null))
                                direct.Add(new CheckProblem(CheckSeverity.Error, where, $"an outcome spawns {spawned.Name}: an outcome spawns ships with no children, a wave, or a Legacy.Spawn"));
                            break;
                        case ThenEffect th: Use(th.Step, where); break;
                        case PayEffect: pays = true; break;
                        case EndEffect { Result: Result.Success }: ends = true; break;
                        case RollEffect { Roll: var roll }:
                            Use(roll, where);
                            if (!seen.Add(roll) || roll.Definition is not { } rd) break;
                            rollsOfMission.Add(roll.Name);
                            chances.Add((roll.Name, ChanceAtDefaults(rd.Chance, defaults)));
                            foreach (var o in rd.Hit.Concat(rd.Miss))
                            {
                                if (o.Weight is { } w) weights.Add((roll.Name, w(defaults)));
                                foreach (var x in o.Do) effects.Push(x);
                            }
                            break;
                    }
                var vanilla = new List<string>();
                if (track < 0 && sd is DefeatStep)
                {
                    if (sd.LeavePolicy != Leave.Pause) vanilla.Add("OnLeave");
                    if (sd.OnEndEffects.Count > 0) vanilla.Add("OnEnd");
                    if (sd.Rows.Count > 0) vanilla.Add("trigger rows");
                }
                // Spec 2635: a row needs what it counts: an Every row a clock (a Stay), an AtShare row a share (a Deliver).
                if (sd is { HasClock: false } && sd.Rows.Any(r => r is EveryRow))
                    direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "an Every row needs a step with a clock (Stay)"));
                if (sd is { HasShare: false } && sd.Rows.Any(r => r is AtShareRow))
                    direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "an AtShare row needs a step with a share (Deliver)"));
                steps.Add(new StepFact(step.Name, sd is CollectPayStep, reads, spawns, sd?.LineText?.MaxLength ?? 0)
                    { Track = track, Ends = ends, VanillaOptions = vanilla });
            }
            if (def.Pay.Count > 0) pays = true;
            // Spec 2624: a group leaves no object to read, and a spawn with a chance (or below one) can be missing.
            var offer = StepTree.WithChildren(def.Spawns).ToList();
            var optional = offer.Where(s => s.Definition?.Chance is not null).SelectMany(s => StepTree.WithChildren([s])).Select(s => s.Name).ToHashSet();
            foreach (var f in steps)
                foreach (string read in f.Reads)
                {
                    if (offer.FirstOrDefault(s => s.Name == read) is { Definition: GroupSpawn })
                        direct.Add(new CheckProblem(CheckSeverity.Error, $"{where} step {f.Id}", $"the step reads the group {read}, which leaves no object; read a spawn in it"));
                    if (optional.Contains(read))
                        direct.Add(new CheckProblem(CheckSeverity.Error, $"{where} step {f.Id}", $"the step reads {read}, which has a chance and can be missing"));
                }
            missions.Add(new MissionFact(where, def.Title, def.Text.MaxLength, [.. StepTree.WithChildren(def.Spawns).Select(s => s.Name)], steps, pays, chances, weights)
                { Risk = def.Risk is { } riskRoll ? (riskRoll.Name, rollsOfMission.Contains(riskRoll.Name)) : null });
        }
        var facts = handles.Select(h => new HandleFact(h.Name, h.Kind, h.Definitions, h.BuiltIn || !h.NeedsDefinition)).ToList();
        var problems = ContentCheckModel.Check(facts, missions, unbound);
        problems.AddRange(direct);
        problems.AddRange(GameIdProblems(handles, knownIds));
        // Spec 2632: a defeat targets ships, and its area is a marker.
        foreach (var step in handles.OfType<Step>())
            if (step.Definition is DefeatStep d)
            {
                if (d.Target.Definition is MarkerSpawn or GroupSpawn)
                    problems.Add(new CheckProblem(CheckSeverity.Error, step.Name, $"Defeat needs a ship spawn; {d.Target.Name} is a {d.Target.Definition.GetType().Name}"));
                if (d.Area is { Definition: not null and not MarkerSpawn and not ExistingSpawn } area)
                    problems.Add(new CheckProblem(CheckSeverity.Error, step.Name, $"the area of a defeat is a marker spawn or an existing object; {area.Name} is a {area.Definition.GetType().Name}"));
            }
        foreach (var page in handles.OfType<Page>())
            foreach (var (choice, i) in (page.Definition?.Choices ?? []).Select((c, i) => (c, i)))
                if (!choice.Gamble && choice.Outcomes.Select(OutcomeKey).Distinct().Count() > 1)
                    problems.Add(new CheckProblem(CheckSeverity.Error, $"{page.Name} choice {i + 1}",
                        "its outcomes differ in more than their text: a gamble in a dialog needs Gamble = true and the user's yes (pillar 2206, spec 2622)"));
        return problems;
    }

    /// <summary>What an outcome does, without its text and weight: two outcomes with the same key differ only in what the players read.</summary>
    static string OutcomeKey(Outcome o) => string.Join("|", o.Money, o.MoneyTech, o.Fame, o.Heat, o.Reputation, o.BuyerPrice, o.UnlockOffer, o.OfferPrice,
        o.ClearWanted, o.Tech, o.Crew, o.CrewLeaves, string.Join(",", o.Resources.Select(r => $"{r.Resource.Value}:{r.Units}:{r.PerTier}")),
        o.DropNear?.Value, o.HullDamage, o.Spawn?.Name, o.Next?.Name, string.Join(",", o.SetFlags.Select(f => f.Name)),
        string.Join(",", o.ClearFlags.Select(f => f.Name)), o.HandOver, o.HandOverPay, o.ContactTurns, o.Result?.Name, o.Effect?.Value);

    /// <summary>Every step handle of a step list, with the steps of All branches.</summary>
    static IEnumerable<Step> AllSteps(IEnumerable<Step> steps) =>
        steps.SelectMany(s => s.Definition is AllStep a ? AllSteps(a.Branches.SelectMany(b => b)).Prepend(s) : [s]);

    /// <summary>
    /// The chance to check at the default tunables: the highest of a growing chance. A heat chance gives its start, or -1 (an error)
    /// when it falls with heat; above 1 at high heat it is a sure hit, so that is no error.
    /// </summary>
    static float ChanceAtDefaults(Chance chance, Tunables t) => chance switch
    {
        FixedChance f => f.Value(t),
        GrowingChance g => Math.Max(g.Start(t), g.Max(t)),
        HeatChance h => h.PerHeat(t) < 0f ? -1f : h.Start(t),
        _ => throw new InvalidOperationException($"unknown chance {chance.GetType().Name}"),
    };

    /// <summary>
    /// Spec 2615: every game ID in the definitions of the handles that the loaded rules do not have. It walks each definition (records,
    /// lists, tuples) by reflection and stops at other handles, which it checks on their own; a game ID type with no known IDs fails.
    /// </summary>
    internal static List<CheckProblem> GameIdProblems(IReadOnlyList<Handle> handles, IReadOnlyDictionary<Type, IReadOnlySet<string>> knownIds)
    {
        var problems = new List<CheckProblem>();
        foreach (var h in handles)
        {
            var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
            Walk(h.DefinitionObject, h.Name);
            void Walk(object? value, string where)
            {
                switch (value)
                {
                    case null or string or Delegate or Handle: return;
                    case IGameId id:
                        if (!knownIds.TryGetValue(id.GetType(), out var known)) throw new InvalidOperationException($"no known IDs of the type {id.GetType().Name}");
                        if (id.Value is null || !known.Contains(id.Value))
                            problems.Add(new CheckProblem(CheckSeverity.Error, where, $"the {id.GetType().Name} '{id.Value}' is not in the loaded rules"));
                        return;
                }
                var type = value.GetType();
                if (type.IsPrimitive || type.IsEnum || value is decimal) return;
                if (!type.IsValueType && !seen.Add(value)) return;
                if (value is System.Collections.IEnumerable items)
                {
                    foreach (var item in items) Walk(item, where);
                    return;
                }
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                foreach (var f in type.GetFields(flags)) Walk(f.GetValue(value), where);
            }
        }
        return problems;
    }
}
