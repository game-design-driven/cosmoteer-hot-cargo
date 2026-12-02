namespace HotCargo.Content;

/// <summary>
/// Spec 2633: the objective tree of a mission's steps. A step that vanilla has becomes the vanilla objective; a run of content steps
/// becomes one content objective, a track. The binding writes the tree as rules; the checks read the same tree, so both agree.
/// </summary>
internal abstract record StepNode;

/// <summary>Vanilla Sequential.</summary>
internal sealed record SequenceNode(IReadOnlyList<StepNode> Items) : StepNode;

/// <summary>Vanilla AnyOrder.</summary>
internal sealed record AnyOrderNode(IReadOnlyList<StepNode> Branches) : StepNode;

/// <summary>Vanilla DefeatShips: a defeat of a spawn of the offer.</summary>
internal sealed record VanillaDefeatNode(Step Step, DefeatStep Defeat) : StepNode;

/// <summary>Vanilla DeliverResources: the players bring a resource to a station.</summary>
internal sealed record VanillaBringNode(Step Step, BringStep Bring) : StepNode;

/// <summary>Vanilla ProtectShips: the mission fails when a ship of an offer spawn dies.</summary>
internal sealed record VanillaProtectNode(Step Step, ProtectStep Protect) : StepNode;

/// <summary>The hand-over runtime (rules type HotCargoHandOver), shared with the rules missions that are not content yet.</summary>
internal sealed record VanillaHandOverNode(Step Step, HandOverStep HandOver) : StepNode;

/// <summary>Vanilla TimeLimit around a node: it fails when the time runs out (spec 2630).</summary>
internal sealed record TimeLimitNode(float Seconds, StepNode Inner) : StepNode;

/// <summary>Vanilla ReceiveRewards.</summary>
internal sealed record CollectPayNode(Step Step) : StepNode;

/// <summary>A content objective that runs these steps in order. The index is its place in <see cref="StepTree.Tracks"/>.</summary>
internal sealed record TrackNode(int Index, IReadOnlyList<Step> Steps) : StepNode;

internal sealed class StepTree
{
    public StepNode Root { get; }
    public IReadOnlyList<IReadOnlyList<Step>> Tracks => _tracks;
    readonly List<IReadOnlyList<Step>> _tracks = [];
    /// <summary>The steps that an outcome starts (Outcomes.Then), each placed right after the step whose outcome starts it.</summary>
    public IReadOnlySet<Step> ThenSteps => _then;
    readonly HashSet<Step> _then = [];
    /// <summary>Steps that the tree cannot place (spec 2630); the checks report them, and content with one does not load.</summary>
    public IReadOnlyList<(Step Step, string Message)> Problems => _problems;
    readonly List<(Step, string)> _problems = [];
    readonly HashSet<Spawn> _offerSpawns;

    /// <param name="offerSpawns">The spawns of the offer and all their children.</param>
    public StepTree(IReadOnlyList<Step> steps, IEnumerable<Spawn> offerSpawns)
    {
        _offerSpawns = [.. offerSpawns];
        Root = Sequence(steps);
    }

    /// <summary>The spawns of the offer and all their children, parents first.</summary>
    public static IEnumerable<Spawn> WithChildren(IEnumerable<Spawn> spawns) =>
        spawns.SelectMany(s => WithChildren(s.Definition?.Children ?? []).Prepend(s));

    /// <summary>The steps in tree order, each with its track index; -1 for a vanilla objective.</summary>
    public IEnumerable<(Step Step, int Track)> Flatten() => Flatten(Root);

    static IEnumerable<(Step, int)> Flatten(StepNode node) => node switch
    {
        SequenceNode s => s.Items.SelectMany(Flatten),
        AnyOrderNode a => a.Branches.SelectMany(Flatten),
        VanillaDefeatNode v => [(v.Step, -1)],
        VanillaProtectNode p => [(p.Step, -1)],
        VanillaBringNode b => [(b.Step, -1)],
        VanillaHandOverNode h => [(h.Step, -1)],
        TimeLimitNode l => Flatten(l.Inner),
        CollectPayNode c => [(c.Step, -1)],
        TrackNode t => t.Steps.Select(s => (s, t.Index)),
        _ => throw new InvalidOperationException($"unknown step node {node.GetType().Name}"),
    };

    StepNode Sequence(IReadOnlyList<Step> steps)
    {
        var items = new List<StepNode>();
        var run = new List<Step>();
        void Flush()
        {
            if (run.Count == 0) return;
            items.Add(new TrackNode(_tracks.Count, [.. run]));
            _tracks.Add([.. run]);
            run.Clear();
        }
        foreach (var step in steps)
        {
            StepNode? node = step.Definition switch
            {
                CollectPayStep => new CollectPayNode(step),
                DefeatStep d when _offerSpawns.Contains(d.Target) => new VanillaDefeatNode(step, d),
                ProtectStep p => new VanillaProtectNode(step, p),
                BringStep b => new VanillaBringNode(step, b),
                HandOverStep h => new VanillaHandOverNode(step, h),
                AllStep a => new AnyOrderNode([.. a.Branches.Select(Sequence)]),
                _ => null,
            };
            if (node is null && step.Definition?.TimeLimitSeconds is null)
            {
                run.Add(step);
                AddThen(step, run);
                continue;
            }
            Flush();
            if (node is null)
            {
                // A content step with a time limit is a track of its own (with the steps that its outcomes start) inside the vanilla TimeLimit.
                run.Add(step);
                AddThen(step, run);
                node = new TrackNode(_tracks.Count, [.. run]);
                _tracks.Add([.. run]);
                run.Clear();
            }
            items.Add(step.Definition?.TimeLimitSeconds is { } limit ? new TimeLimitNode(limit, node) : node);
        }
        Flush();
        return items.Count == 1 ? items[0] : new SequenceNode(items);
    }

    /// <summary>
    /// Places the steps that the outcomes of a step start right after it, and theirs after them. A step runs once, so a second start
    /// (also a cycle) is a problem and is not placed again. Only a content step can follow an outcome: the vanilla kinds have a place
    /// of their own in the tree.
    /// </summary>
    void AddThen(Step step, List<Step> run)
    {
        foreach (var then in ThenOf(step))
        {
            if (!_then.Add(then))
            {
                _problems.Add((then, "two outcomes start the step (or it starts itself): a step runs once, so give each outcome its own step"));
                continue;
            }
            if (then.Definition is CollectPayStep or AllStep or ProtectStep or HandOverStep or BringStep || then.Definition is DefeatStep d && _offerSpawns.Contains(d.Target) || then.Definition?.TimeLimitSeconds is not null)
            {
                _problems.Add((then, "an outcome starts only a content step: not CollectPay, All, Protect, HandOver, Bring, a defeat of an offer spawn, or a step with a time limit"));
                continue;
            }
            run.Add(then);
            AddThen(then, run);
        }
    }

    /// <summary>The steps that the end effects of a step start, through its rolls too, in effect order.</summary>
    internal static IEnumerable<Step> ThenOf(Step step)
    {
        var seen = new HashSet<Roll>();
        var todo = new Queue<Effect>(step.Definition?.OnEndEffects ?? []);
        while (todo.TryDequeue(out var e))
            switch (e)
            {
                case ThenEffect t: yield return t.Step; break;
                case RollEffect { Roll: var r } when seen.Add(r) && r.Definition is { } d:
                    foreach (var x in d.Hit.Concat(d.Miss).SelectMany(o => o.Do)) todo.Enqueue(x);
                    break;
            }
    }
}
