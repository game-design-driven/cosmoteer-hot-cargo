using HotCargo.Core;

namespace HotCargo.Hunters;

/// <summary>Entry point of the Hunters area. Mod.Boot calls Register once at startup, before the game starts.</summary>
public static class HunterArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) =>
        {
            var stages = t.Heat.Stages.Select(s => s.Name).ToList();
            foreach (string name in stages)
                require(t.Hunters.Stages.Any(r => r.Name == name), $"Hunters.Stages has no response for heat stage '{name}'");
            foreach (var r in t.Hunters.Stages)
                require(stages.Contains(r.Name), $"Hunters.Stages names '{r.Name}', which is not a Heat.Stages name");
            require(t.Hunters.SpawnDistanceMin > 0 && t.Hunters.SpawnDistanceMax >= t.Hunters.SpawnDistanceMin, "Hunters.SpawnDistanceMin must be above 0 and at most SpawnDistanceMax");
            t.Hunters.Validate(require);
        });
        ToolkitHooks.Facts = new RunFacts();
        Run.Hooks.StageStarted += HunterSpawner.OnStageStarted;
        Run.Hooks.StrikeWave += HunterSpawner.OnStrikeWave;
        Run.Hooks.StartHunterResponse = (run, sim, name) => Errors.Guard("hunter spawn", () => HunterSpawner.StartStage(run, sim, name));
        Run.Hooks.Tick += HunterSpawner.OnTick;
        Run.Hooks.SystemEntered += HunterSpawner.OnSystemEntered;
        Run.Hooks.TunablesApplied += HunterSpawner.OnTunablesApplied;
    }
}
