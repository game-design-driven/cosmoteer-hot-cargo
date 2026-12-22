using System.Reflection;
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
                            if (spawned.Definition is not (ShipsSpawn { Children.Count: 0 } or WaveSpawn { Children.Count: 0 } or null))
                                direct.Add(new CheckProblem(CheckSeverity.Error, where, $"an outcome spawns {spawned.Name}: an outcome spawns ships with no children, or a wave"));
                            if (spawned.Definition is WaveSpawn { Wants.Target: var wanted } && wanted.Definition is not (ShipsSpawn or ExistingSpawn or MinerSpawn))
                                direct.Add(new CheckProblem(CheckSeverity.Error, where, $"the wave {spawned.Name} wants {wanted.Name}, which is no ship spawn"));
                            break;
                        case ThenEffect th: Use(th.Step, where); break;
                        case RememberEffect { Ship: var remembered }:
                            Use(remembered, where);
                            if (remembered.Definition is not (ShipsSpawn or ExistingSpawn or null))
                                direct.Add(new CheckProblem(CheckSeverity.Error, where, $"a memory names {remembered.Name}, which is no ship spawn"));
                            break;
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
                // Spec 2637: a Confirm order needs a step rule to wait for, once; a Boost order raises a wave of the mission.
                int confirms = sd?.Orders.Count(o => o.Order is ConfirmOrder) ?? 0;
                if (confirms > 0 && sd is { CanConfirm: false })
                    direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a Confirm order needs a step with a rule to confirm (Deliver)"));
                if (confirms > 1) direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a step has at most one Confirm order"));
                foreach (var boost in sd?.Orders.Select(o => o.Order).OfType<BoostOrder>() ?? [])
                {
                    Use(boost.Wave, where);
                    if (boost.Wave.Definition is not WaveSpawn)
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, $"a Boost order raises a wave; {boost.Wave.Name} is no wave spawn"));
                }
                // Spec 2632: a hand-over goes through the contact's page (with or without an item), or takes a ship on arrival; without an item, the step line names it.
                if (sd is HandOverStep h)
                {
                    if (h.Ship is not null && (h.Item is not null || h.Page is not null))
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a ship hand-over has no item and no page"));
                    if (h.Ship is null && h.Page is null)
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a hand-over needs the contact's page, or a ship to deliver"));
                    if (h.Item is null && sd.LineText is null)
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a hand-over without an item needs a line that names the exchange"));
                    if (h.Source is not null && (h.Item is null || h.GiveOnAccept || h.Source.Definition is not ShipsSpawn))
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a hand-over source is a ship spawn that holds the item, which the accept does not give"));
                    if (h.Area is { Definition: not MarkerSpawn })
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "the hand-over area is a marker spawn"));
                    if (h.Contact.Definition is not (ShipsSpawn or ExistingSpawn))
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "the hand-over contact is a ship spawn or an existing station"));
                }
                // Spec 2632: a bring goes to a station of the world, and a range of at least one unit.
                if (sd is BringStep b)
                {
                    if (b.To.Definition is not ExistingSpawn)
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a bring goes to an existing object (a station)"));
                    if (b.Min < 1 || b.Max < b.Min)
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a bring needs 1 <= Min <= Max"));
                    if (b.Area is { Definition: not MarkerSpawn })
                        direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "the bring area is a marker spawn"));
                }
                // Spec 2632: the mission part goes on the hull of one spawned ship, and the step names it while it waits.
                if (sd is RecoverStep { From.Definition: not ShipsSpawn })
                    direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a recover step takes its part from a ship spawn"));
                if (sd is RecoverStep && sd.LineText is null)
                    direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "a recover step needs a line that names the part"));
                // Spec 336: only the vanilla objective (a defeat of an offer spawn) has a tier to sum.
                if (track >= 0 && sd is DefeatStep { SumValue: true })
                    direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "SumValue applies only to a defeat of an offer spawn (the vanilla objective)"));
                if (sd is StayStep { Holds: true, Place.Definition: not ShipsSpawn })
                    direct.Add(new CheckProblem(CheckSeverity.Error, step.Name, "only a ship place holds (Stay.Holds)"));
                steps.Add(new StepFact(step.Name, sd is CollectPayStep, reads, spawns, sd?.LineText?.MaxLength ?? 0)
                    { Track = track, Ends = ends, VanillaOptions = vanilla });
            }
            if (def.Pay.Count > 0) pays = true;
            // Spec 2624, 2626: an outcome mission places from the fleet; a board offer places from the system center, never the fleet.
            foreach (var s in def.Offer is FromOutcomeOffer ? def.Spawns.Where(s => s.Definition is not (null or ExistingSpawn) && s.Definition.Anchor == Anchor.Parent) : [])
                direct.Add(new CheckProblem(CheckSeverity.Error, s.Name, "a spawn of an outcome mission places from the fleet (Anchor.Fleet) or a tag"));
            foreach (var s in def.Offer is BoardOffer ? StepTree.WithChildren(def.Spawns).Where(s => s.Definition?.Anchor == Anchor.Fleet) : [])
                direct.Add(new CheckProblem(CheckSeverity.Error, s.Name, "a board offer has no fleet to place from (Anchor.Fleet)"));
            // Spec 2628: the stage gives a stage mission its terms and its faction (by its where).
            if (def.Offer is StageOffer && def.Terms is not null)
                direct.Add(new CheckProblem(CheckSeverity.Error, mission.Name, "a stage mission takes its terms from the stage (StageDef.Terms)"));
            if (def.Offer is StageOffer && def.Faction is not NoFaction)
                direct.Add(new CheckProblem(CheckSeverity.Error, mission.Name, "a stage mission takes its faction from the stage's where"));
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
        problems.AddRange(TokenProblems(handles));
        // Spec 2661: a sector gate behind the Buyer's sector never opens in a default run.
        int lastSector = defaults.Journey.RunSectorCount;
        var gates = handles.OfType<Page>().Select(p => (p.Name, First: p.Definition?.Need?.MinSector ?? 0))
            .Concat(handles.OfType<Chain>().Select(c => (c.Name, First: c.Definition?.MinSector ?? 0)));
        foreach (var (name, first) in gates.Where(g => g.First > lastSector))
            problems.Add(new CheckProblem(CheckSeverity.Error, name, $"MinSector {first} is behind the Buyer's sector ({lastSector}, Journey.RunSectorCount): it never shows in a default run"));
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
        {
            // Spec 2626: an outcome starts a mission that comes from an outcome, and it does not also spawn a spawn (one spawn name).
            var options = page.Definition?.Options ?? [];
            var outcomes = (page.Definition?.Choices ?? []).SelectMany(c => c.Outcomes).Concat(options.SelectMany(o => new[] { o.Effect, o.Once, o.Risk }).OfType<Outcome>());
            foreach (var o in outcomes.Where(o => o.Mission is not null))
            {
                if (o.Spawn is not null)
                    problems.Add(new CheckProblem(CheckSeverity.Error, page.Name, $"an outcome spawns {o.Spawn.Name} and starts {o.Mission!.Name}: one of them"));
                if (o.Mission!.Definition is { Offer: not FromOutcomeOffer })
                    problems.Add(new CheckProblem(CheckSeverity.Error, page.Name, $"an outcome starts {o.Mission.Name}, which has no Offers.FromOutcome"));
            }
            // Spec 2622: a chance on an option is a gamble that the option row does not show.
            foreach (var option in options.Where(o => o.RiskChance > 0f))
                problems.Add(new CheckProblem(CheckSeverity.Error, page.Name, $"the option '{option.Text.Render(t => t.Key.ToString())}' has a hidden chance (RiskChance): make its price sure (pillar 2206, spec 2622)"));
            foreach (var (choice, i) in (page.Definition?.Choices ?? []).Select((c, i) => (c, i)))
                if (!choice.Gamble && choice.Outcomes.Select(OutcomeKey).Distinct().Count() > 1
                    && !ContentCheckModel.DecidedByTech(choice.Outcomes.Select(o => (o.Weight, o.WeightPerHeat, o.WeightPerTech)).ToList()))
                    problems.Add(new CheckProblem(CheckSeverity.Error, $"{page.Name} choice {i + 1}",
                        "its outcomes differ in more than their text: a gamble in a dialog needs Gamble = true and the user's yes (pillar 2206, spec 2622)"));
        }
        // Spec 2628: a stage names a mission that a chain stage starts.
        foreach (var stage in handles.OfType<Stage>())
            if (stage.Definition?.Mission is { Definition: { Offer: not StageOffer } } m)
                problems.Add(new CheckProblem(CheckSeverity.Error, stage.Name, $"the stage names {m.Name}, which has no Offers.Stage"));
        return problems;
    }

    /// <summary>
    /// Spec 2618: a page shows only page tokens, a mission only mission tokens, and a mission token reads a handle of its own mission, of
    /// the kind that the token names. The texts and handles of a mission are what its definition reaches.
    /// </summary>
    internal static List<CheckProblem> TokenProblems(IReadOnlyList<Handle> handles)
    {
        var problems = new List<CheckProblem>();
        foreach (var page in handles.OfType<Page>())
            foreach (var token in Reach(page).Texts.SelectMany(t => t.Tokens).Where(t => t.Use == TokenUse.Mission))
                problems.Add(new CheckProblem(CheckSeverity.Error, page.Name, $"the mission token {token.Key} cannot show on a page"));
        foreach (var mission in handles.OfType<Mission>())
        {
            var (texts, reached) = Reach(mission);
            foreach (var token in texts.SelectMany(t => t.Tokens))
            {
                if (token.Use == TokenUse.Page)
                    problems.Add(new CheckProblem(CheckSeverity.Error, mission.Name, $"the page token {token.Key} cannot show in a mission"));
                else if (token.Subject is { } subject && !reached.Contains(subject))
                    problems.Add(new CheckProblem(CheckSeverity.Error, mission.Name, $"the token {token.Key} reads {subject.Name}, which is not part of this mission"));
                else if (!SubjectFits(token.SubjectKind, token.Subject))
                    problems.Add(new CheckProblem(CheckSeverity.Error, mission.Name,
                        $"the token {token.Key} needs a subject of the kind {token.SubjectKind}; {token.Subject?.Name ?? "none"} is not"));
            }
        }
        return problems;
    }

    static bool SubjectFits(TokenSubject kind, Handle? subject) => kind switch
    {
        TokenSubject.None => subject is null,
        TokenSubject.Roll => subject is Roll,
        TokenSubject.Ships => subject is Spawn { Definition: ShipsSpawn or WaveSpawn or ExistingSpawn or MinerSpawn or BaseSpawn },
        TokenSubject.Objects => subject is Spawn { Definition: not null and not GroupSpawn },
        TokenSubject.WatchedMarker => subject is Spawn { Definition: MarkerSpawn { OnRoute: WatchedRoute } },
        TokenSubject.Stay => subject is Step { Definition: StayStep },
        TokenSubject.StayWithLoss => subject is Step { Definition: StayStep { LostSeconds: not null } },
        TokenSubject.TimeLimit => subject is Step { Definition.TimeLimitSeconds: not null },
        TokenSubject.Deadline => subject is Step { Definition: ReachStep { Deadline: not null } },
        TokenSubject.Field => subject is Spawn { Definition: FieldSpawn },
        TokenSubject.Mine => subject is Step { Definition: MineStep },
        TokenSubject.Within => subject is Step { Definition: DeliverStep { Within: not null } },
        TokenSubject.Boost => subject is Step { Definition: { } sd } && sd.Orders.Count(o => o.Order is BoostOrder) == 1,
        TokenSubject.Intercept => subject is Step { Definition: InterceptStep },
        TokenSubject.Waves => subject is Step { Definition: { } sd } && sd.Rows.Any(r => r is AtShareRow or EveryRow) && (sd is StayStep || !sd.Rows.Any(r => r is EveryRow)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "no subject rule"),
    };

    /// <summary>
    /// The texts and handles that a handle's definition reaches: its records, lists and the definitions of the handles that they name.
    /// Reflection, so a new text field or effect needs no second list.
    /// </summary>
    static (List<Text> Texts, HashSet<Handle> Handles) Reach(Handle root)
    {
        var texts = new List<Text>();
        var handles = new HashSet<Handle>(ReferenceEqualityComparer.Instance);
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var todo = new Stack<object>([root]);
        while (todo.TryPop(out var o))
        {
            if (!seen.Add(o)) continue;
            switch (o)
            {
                case Text text: texts.Add(text); break;
                case Handle h:
                    handles.Add(h);
                    // A page that starts a mission does not show the mission's texts, and a mission does not show the texts of the pages
                    // that its steps open (a hand-over page): each surface checks its own texts.
                    bool otherSurface = h is Mission ? !ReferenceEquals(h, root) : h is Page && root is Mission;
                    if (h.DefinitionObject is { } d && !otherSurface) todo.Push(d);
                    break;
                case string or Delegate: break;
                case System.Collections.IEnumerable list:
                    foreach (var x in list) if (x is not null) todo.Push(x);
                    break;
                default:
                    if (o.GetType().Namespace != typeof(Handle).Namespace) break;
                    foreach (var p in o.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        if (p.GetIndexParameters().Length == 0 && p.Name != "EqualityContract" && p.GetValue(o) is { } v) todo.Push(v);
                    break;
            }
        }
        return (texts, handles);
    }

    /// <summary>What an outcome does, without its text and weight: two outcomes with the same key differ only in what the players read.</summary>
    static string OutcomeKey(Outcome o) => string.Join("|", o.Money, o.MoneyTech, o.Fame, o.Heat, o.Reputation, o.BuyerPrice, o.UnlockOffer, o.OfferPrice,
        o.ClearWanted, o.Tech, o.Crew, o.CrewLeaves, string.Join(",", o.Resources.Select(r => $"{r.Resource.Value}:{r.Units}:{r.PerTier}")),
        o.DropNear?.Value, o.HullDamage, o.Spawn?.Name, o.Mission?.Name, o.Next?.Name, string.Join(",", o.SetFlags.Select(f => f.Name)),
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
    /// lists, tuples) by reflection and stops at other handles, which it checks on their own; a game ID type with no known IDs fails. A
    /// wave's size is walked at the default tunables.
    /// </summary>
    internal static List<CheckProblem> GameIdProblems(IReadOnlyList<Handle> handles, IReadOnlyDictionary<Type, IReadOnlySet<string>> knownIds)
    {
        var problems = new List<CheckProblem>();
        var defaults = new Tunables();
        // A tag that a content spawn puts on its objects is a game tag too: the binding writes it into the spawn's rules.
        if (knownIds.TryGetValue(typeof(Tag), out var ruleTags))
            knownIds = new Dictionary<Type, IReadOnlySet<string>>(knownIds)
            {
                [typeof(Tag)] = ruleTags.Concat(handles.OfType<Spawn>().SelectMany(s => s.Definition?.Tags ?? []).Select(t => t.Value).OfType<string>())
                    .ToHashSet(StringComparer.Ordinal),
            };
        foreach (var h in handles)
        {
            var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
            Walk(h.DefinitionObject, h.Name);
            void Walk(object? value, string where)
            {
                switch (value)
                {
                    // A wave's size comes from tunables: its ship tags are checked at the default tunables.
                    case Tuned<Wave> size: Walk(size(defaults), where); return;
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
