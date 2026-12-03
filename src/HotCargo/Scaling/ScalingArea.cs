using Cosmoteer.Modes;
using HotCargo.Core;

namespace HotCargo.Scaling;

/// <summary>Entry point of the Scaling area (spec 330 to 336). Mod.Boot calls Register once at startup.</summary>
public static class ScalingArea
{
    public static void Register()
    {
        Run.Hooks.NewRunStarted += OnNewRun;
        ScalingAutotest.Register();
    }

    /// <summary>Takes the new-game setting into the run state and puts a vanilla init back, so the save needs no mod type for it.</summary>
    static void OnNewRun(Run run)
    {
        if (run.Mode.Init is HotCargoCareerInit init)
        {
            run.State.EnemyScale = init.EnemyScale;
            ((GameModeManager)run.Mode).Init = init.ToPlain();
        }
        Log.Info($"scaling: enemy setting {run.State.EnemyScale:0.0}, {EnemyScale.Players(run.Game)} players, factor {EnemyScale.Factor(run.Game.Sim):0.00}");
    }
}
