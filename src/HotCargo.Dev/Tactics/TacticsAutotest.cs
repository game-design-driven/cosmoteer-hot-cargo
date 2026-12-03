using HotCargo.Dev;

namespace HotCargo.Tactics;

/// <summary>Autotest commands and fields for the Tactics area.</summary>
internal static class TacticsAutotest
{
    internal static void Register()
    {
        foreach (string name in TacticsLog.Names)
            Autotest.Fields[$"tactic_{name}"] = () => TacticsLog.Count(name);
        // tacticlog on|off: turns Debug.TacticsLog on for this run, without a tunables file change. Test only.
        Autotest.Commands["tacticlog"] = arg => Autotest.RequireRun().T.Debug.TacticsLog = arg != "off";
        RepairAutotest.Register();
        PoolAutotest.Register();
    }
}
