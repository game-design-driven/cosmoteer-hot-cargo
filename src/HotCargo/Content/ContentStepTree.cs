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

/// <summary>Vanilla ReceiveRewards.</summary>
internal sealed record CollectPayNode(Step Step) : StepNode;

/// <summary>A content objective that runs these steps in order. The index is its place in <see cref="StepTree.Tracks"/>.</summary>
internal sealed record TrackNode(int Index, IReadOnlyList<Step> Steps) : StepNode;

internal sealed class StepTree
{
    public StepNode Root { get; }
    public IReadOnlyList<IReadOnlyList<Step>> Tracks => _tracks;
    readonly List<IReadOnlyList<Step>> _tracks = [];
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
                AllStep a => new AnyOrderNode([.. a.Branches.Select(Sequence)]),
                _ => null,
            };
            if (node is null)
            {
                run.Add(step);
                continue;
            }
            Flush();
            items.Add(node);
        }
        Flush();
        return items.Count == 1 ? items[0] : new SequenceNode(items);
    }
}
