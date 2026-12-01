namespace HotCargo.Content;

/// <summary>Spec 2660: an error turns off a mod's content; a warning shows.</summary>
public enum CheckSeverity { Error, Warning }

public sealed record CheckProblem(CheckSeverity Severity, string Where, string Message)
{
    public string Line => $"{(Severity == CheckSeverity.Error ? "error" : "warning")} {Where}: {Message}";
}

/// <summary>A handle: its full ID, kind, and how often content defined it.</summary>
public sealed record HandleFact(string FullId, string Kind, int Definitions, bool BuiltIn);

/// <summary>A step of a mission: whether it is hidden, the spawns that it reads, the spawns and steps that its effects spawn and start.</summary>
public sealed record StepFact(string Id, bool Hidden, bool CollectPay, IReadOnlyList<string> Reads, IReadOnlyList<string> Spawns, IReadOnlyList<string> Starts, int LineLength)
{
    /// <summary>The content objective (track) that runs the step (spec 2633); -1 for a vanilla objective.</summary>
    public int Track { get; init; }
    /// <summary>An effect of the step ends the mission.</summary>
    public bool Ends { get; init; }
    /// <summary>Content options on a vanilla objective (Line, Hidden, OnLeave, OnEnd): the vanilla objective cannot run them.</summary>
    public IReadOnlyList<string> VanillaOptions { get; init; } = [];
}

/// <summary>A mission: its texts, the spawns of its offer, its steps in order, whether an effect adds pay, and the chances and weights at the default tunables.
/// Pay waits at a station when the last step is CollectPay, else it pays at the site (spec 2627).</summary>
public sealed record MissionFact(string Id, string Title, int TextLength, IReadOnlyList<string> OfferSpawns, IReadOnlyList<StepFact> Steps, bool Pays,
    IReadOnlyList<(string Roll, float Chance)> Chances, IReadOnlyList<(string Roll, float Weight)> Weights)
{
    /// <summary>The risk roll of the offer (spec 38), and whether a step of the mission runs it.</summary>
    public (string Roll, bool OfMission)? Risk { get; init; }
}

/// <summary>Spec 2661, 2662, 2666: the content checks that need no game state. Pure; the unit tests call it.</summary>
public static class ContentCheckModel
{
    public const int MaxTitle = 40, MaxLine = 70, MaxText = 600;

    /// <param name="unbound">Handles that content uses but that no story field holds: one line each, naming where.</param>
    public static List<CheckProblem> Check(IReadOnlyList<HandleFact> handles, IReadOnlyList<MissionFact> missions, IReadOnlyList<string> unbound)
    {
        var problems = new List<CheckProblem>();
        void Error(string where, string message) => problems.Add(new CheckProblem(CheckSeverity.Error, where, message));
        void Warn(string where, string message) => problems.Add(new CheckProblem(CheckSeverity.Warning, where, message));

        // IDs are unique for each kind: a flag and a page may share a name, as they do in the runtime.
        foreach (var twice in handles.GroupBy(h => (h.Kind, h.FullId)).Where(g => g.Count() > 1)) Error(twice.Key.FullId, $"two {twice.Key.Kind} handles have this ID");
        foreach (var h in handles.Where(h => !h.BuiltIn))
        {
            if (h.Definitions == 0) Error(h.FullId, $"the {h.Kind} has no definition: call Is(...) in Define");
            if (h.Definitions > 1) Error(h.FullId, $"the {h.Kind} is defined {h.Definitions} times");
        }
        foreach (string u in unbound) Error(u, "a handle must be a field of a story, so it has an ID");

        foreach (var m in missions)
        {
            if (m.Title.Length > MaxTitle) Warn(m.Id, $"the title has {m.Title.Length} characters; at most {MaxTitle} read at a glance");
            if (m.TextLength > MaxText) Warn(m.Id, $"the text can reach {m.TextLength} characters; at most {MaxText}");
            if (m.Steps.Count == 0) Error(m.Id, "the mission has no steps");
            for (int i = 0; i < m.Steps.Count - 1; i++)
                if (m.Steps[i].CollectPay) Error(m.Id, "Steps.CollectPay must be the last step");

            // Spec 2633: each track runs in its own objective, so an outcome starts steps and spawns places only for its own track.
            foreach (var track in m.Steps.GroupBy(s => s.Track))
            {
                var started = track.SelectMany(s => s.Starts).ToHashSet(StringComparer.Ordinal);
                // A track passes an unstarted hidden step at once, so only an earlier step can start it.
                var startedBefore = new HashSet<string>(StringComparer.Ordinal);
                var available = m.OfferSpawns.ToHashSet(StringComparer.Ordinal);
                foreach (var s in track)
                {
                    string where = $"{m.Id} step {s.Id}";
                    if (s.Hidden && !startedBefore.Contains(s.Id)) Error(where, "the step is hidden and no earlier step of its branch starts it (spec 2630)");
                    startedBefore.UnionWith(s.Starts);
                    if (!s.Hidden && started.Contains(s.Id)) Error(where, "an outcome starts the step, but the step is not hidden: it runs in order anyway");
                    foreach (string read in s.Reads.Where(r => !available.Contains(r) && !s.Spawns.Contains(r)))
                        Error(where, $"the step reads the spawn {read}, which this mission does not spawn before the step in its branch (spec 2661)");
                    if (s.LineLength > MaxLine) Warn(where, $"the line can reach {s.LineLength} characters; at most {MaxLine}");
                    if (s.VanillaOptions.Count > 0)
                        Error(where, $"a defeat of an offer spawn is the vanilla objective, and it cannot run {string.Join(", ", s.VanillaOptions)}: remove them, or defeat a spawn of an outcome");
                    available.UnionWith(s.Spawns);
                }
            }
            foreach (var s in m.Steps)
                foreach (string id in s.Starts)
                    if (m.Steps.FirstOrDefault(x => x.Id == id) is { } target && target.Track != s.Track)
                        Error($"{m.Id} step {id}", $"the step {s.Id} of another branch starts it; a branch starts only its own steps (spec 2633)");
            if (m.Steps.Any(s => s.Ends) && m.Steps.Any(s => s.Track != 0 && !s.CollectPay))
                Error(m.Id, "End ends one objective of the mission, so it needs a mission of one branch with no vanilla objective (spec 2633)");
            if (m.Risk is { OfMission: false } risk) Error(m.Id, $"the risk roll {risk.Roll} is not a roll of this mission's steps");
            foreach (var (roll, chance) in m.Chances)
                if (chance is < 0f or > 1f || float.IsNaN(chance)) Error($"{m.Id} roll {roll}", $"the chance at the default tunables is {chance}; it must lie in 0 to 1");
            foreach (var (roll, weight) in m.Weights)
                if (weight < 0f || float.IsNaN(weight)) Error($"{m.Id} roll {roll}", $"a weight at the default tunables is {weight}; it must not be negative");
        }
        return problems;
    }
}
