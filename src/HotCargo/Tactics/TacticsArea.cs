using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Tactics;

/// <summary>Entry point of the Tactics area. Mod.Boot calls Register once at startup, before the game starts.</summary>
public static class TacticsArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) =>
        {
            var stages = t.Heat.Stages.Select(s => s.Name).ToList();
            t.Tactics.Validate(require, Cosmoteer.GameApp.Assets?.Rules is null ? null : static n => Cosmoteer.GameApp.Rules.TryGetNebulaTypeRules(new(n), out _));
            foreach (var tactic in Enum.GetValues<Tactic>())
            {
                string min = TacticGate.Settings(t.Tactics, tactic).MinStage;
                require(min.Length == 0 || stages.Contains(min), $"Tactics.{tactic}MinStage '{min}' is not a Heat.Stages name");
            }
        });
        foreach (string name in TacticsLog.Names)
            Autotest.Fields[$"tactic_{name}"] = () => TacticsLog.Count(name);
        // tacticlog on|off: turns Debug.TacticsLog on for this run, without a tunables file change. Test only.
        Autotest.Commands["tacticlog"] = arg => Autotest.RequireRun().T.Debug.TacticsLog = arg != "off";
        RepairAutotest.Register();
        PoolAutotest.Register();
    }
}
