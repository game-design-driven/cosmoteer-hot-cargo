using HotCargo.Core;
using HotCargo.Ui;

namespace HotCargo.Tech;

/// <summary>Tech status line and breakdown tooltip for the HUD heat panel.</summary>
static class TechPanel
{
    public static (string Line, string Tip) Display(Run run)
    {
        var s = run.State;
        long value = run.TechValue();
        string tip = BreakdownText.Tooltip(UxKit.Format("TechTipFmt", value.ToString("N0")), run.TechValueTerms(), higherIsGood: true);
        // Spec 1550: tech in normal storage decays; its line goes under the tech line.
        string line = (LossTimer.PanelLine(run) ?? UxKit.Format("TechFmt", s.FleetTech, value.ToString("N0")) + TechSplit(run, s.FleetTech))
            + (TechDecay.PanelLine(run) is { } decay ? "\n" + decay : "");
        return (line, tip);
    }

    /// <summary>
    /// Spec 449: where the tech is, under the total. Inside the total: the local player's share in co-op (when others hold some too)
    /// the units in derelict ships and tech that waits for a rebuilt vault (spec 1554). Outside it: crates in space and tech that hunters hold.
    /// Empty when the total says it all.
    /// </summary>
    static string TechSplit(Run run, int total)
    {
        var sim = run.Game.Sim;
        var (mine, derelict) = Vaults.Split(sim, run.Game.LocalPlayerIndex);
        int crates = Vaults.CrateUnits(sim);
        int hunters = run.State.Tech.HunterHeld.Sum(h => h.Units);
        int waiting = run.State.Tech.Waiting.Sum(w => w.Units);
        var parts = new List<string>(5);
        if (run.IsMultiplayer && mine != total) parts.Add(UxKit.Format("TechYouFmt", mine));
        if (derelict > 0) parts.Add(UxKit.Format("TechDerelictFmt", derelict));
        if (waiting > 0) parts.Add(UxKit.Format("TechWaitingFmt", waiting));
        if (crates > 0) parts.Add(UxKit.Format("TechCratesFmt", crates));
        if (hunters > 0) parts.Add(UxKit.Format("TechHuntersFmt", hunters));
        return parts.Count == 0 ? "" : $"\n<gray>{string.Join(", ", parts)}</gray>";
    }
}
