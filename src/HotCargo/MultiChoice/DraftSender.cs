using System.Runtime.CompilerServices;
using HotCargo.Core;

namespace HotCargo.MultiChoice;

/// <summary>
/// UI side of the shared drafts (spec 592): a select or clear goes out at once; a dragged slider sends at most every
/// <see cref="SendSeconds"/>, then its last value. Dialogs call <see cref="Flush"/> every frame. It only sends MP inputs.
/// Scoped per <see cref="Run"/> so stale slider packets never flush into a newly loaded or restarted run.
/// </summary>
public static class DraftSender
{
    sealed class RunDrafts
    {
        public readonly Dictionary<(string Domain, int Serial, int Option), int> Pending = new();
        public readonly Dictionary<(string Domain, int Serial, int Option), double> LastSend = new();
    }

    static readonly ConditionalWeakTable<Run, RunDrafts> States = new();
    const double SendSeconds = 0.25;

    static RunDrafts For(Run run) => States.GetOrCreateValue(run);

    public static void Toggle(Run run, string domain, int serial, int option, bool select, int value)
    {
        if (States.TryGetValue(run, out var state)) state.Pending.Remove((domain, serial, option));
        run.Game.NetManager.EnqueueInput(new MultiChoiceInput(domain, serial, option, select, value));
    }

    /// <summary>A new slider value of a selected option. It goes out now or with a later <see cref="Flush"/>.</summary>
    public static void Value(string domain, int serial, int option, int value)
    {
        if (Run.Current is not { } run) return;
        For(run).Pending[(domain, serial, option)] = value;
        Flush();
    }

    public static void Flush()
    {
        if (Run.Current is not { } run || !States.TryGetValue(run, out var state) || state.Pending.Count == 0) return;
        double now = Halfling.App.Clock.Time.Seconds; // determinism: UI draft hover send rate limit only
        // Old pages leave their send times behind; they matter only for SendSeconds.
        if (state.LastSend.Count > 256) state.LastSend.Clear();
        foreach (var (key, value) in state.Pending.ToList())
        {
            if (now - state.LastSend.GetValueOrDefault(key, double.MinValue) < SendSeconds) continue;
            run.Game.NetManager.EnqueueInput(new MultiChoiceInput(key.Domain, key.Serial, key.Option, true, value));
            state.LastSend[key] = now;
            state.Pending.Remove(key);
        }
    }
}
