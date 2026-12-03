using HotCargo.Core;

namespace HotCargo.RunRecord;

/// <summary>Entry point of the RunRecord area (spec 1220 to 1226): past runs of this machine. Mod.Boot calls Register once.</summary>
public static class RunRecordArea
{
    public static void Register()
    {
        Run.Hooks.Tick += (run, _, _) => run.State.RunRecord.PeakHeat = Math.Max(run.State.RunRecord.PeakHeat, run.State.Heat);
        Run.Hooks.Frame += run => Errors.Guard("run record", () => Recorder.Update(run));
        Ui.RunEndUi.EndScreenBody = run => RecordRows.EndScreen(Recorder.Entry(run), run.State.EndReason);
        RunRecordAutotest.Register();
    }
}
