using HotCargo.Core;
using HotCargo.Hunters;
using HotCargo.SharedChoice;
using HotCargo.Ui;

namespace HotCargo.Pursuit;

/// <summary>Entry point of the Pursuit area (spec 900 to 949). Mod.Boot calls Register after the Hunters area, so its stage hooks see the spawned ships.</summary>
public static class PursuitArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) => t.Pursuit.Validate(require, t.Heat.Stages.Select(s => s.Name).ToList()));
        HunterSpawner.ScaleShips = Director.ScaleShips;
        Run.Hooks.StrikeWaveIntervalFactor = Director.IntervalFactor;
        Run.Hooks.GameStarted += _ => Outage.LastBlockedShownAt = double.MinValue;
        Run.Hooks.HeatGainsBlocked = Outage.Active;
        Run.Hooks.HeatGainBlocked += Outage.OnGainBlocked;
        HunterOrders.Overrides.Add(ship => Run.Current is { } run && run.PressureActive && (Scout.Override(run, ship) || Blockade.Override(run, ship)));
        HunterOrders.StasisGoal = (sim, id) => Run.Current is { } run && run.PressureActive ? Scout.StasisGoal(run, id) ?? Blockade.StasisGoal(run, sim, id) : null;
        Run.Hooks.StageStarted += (run, sim, stage) => Errors.Guard("pursuit stage", () =>
        {
            Scout.OnStageStarted(run, sim, stage);
            Blockade.OnStageStarted(run, sim, stage);
        });
        Run.Hooks.Tick += (run, sim, _) => Errors.Guard("pursuit tick", () =>
        {
            Removals.Tick(run, sim);
            if (!run.PressureActive) return;
            Scout.Tick(run, sim);
            Blockade.Tick(run, sim);
            Outage.Tick(run, sim);
            Hacker.Tick(run, sim);
        });
        Run.Hooks.SystemEntered += OnSystemEntered;
        // First provider: the hacker owns his page's shared choices (one domain per page), and diplomacy then adds nothing there.
        CommsHail.Providers.Insert(0, Hacker.Instance);
        SharedChoices.Register(Hacker.Instance);
        HeatPanel.OutageDisplay = (run, now) =>
        {
            bool active = Outage.Active(run);
            bool blocked = now - Outage.LastBlockedShownAt < 2.5;
            if (!active && !blocked) return null;
            return new HeatPanel.OutageView(
                active,
                active ? PursuitText.Blue(PursuitText.Format("PanelOutageFmt", PursuitModel.Clock(Outage.SecondsLeft(run)))) : null,
                blocked ? PursuitText.Blue(PursuitText.Text("PanelBlocked")) : null,
                PursuitText.OutageColor);
        };
        PursuitAutotest.Register();
    }

    /// <summary>Scouts, blockade ships and ships that jump out stay in the old system. The outage timer lasts across the jump.</summary>
    static void OnSystemEntered(Run run, bool firstVisit)
    {
        var s = run.State.Pursuit;
        s.Scouts.Clear();
        s.Blockaders.Clear();
        s.BlockadeRelay = null;
        s.Removals.Clear();
        Outage.OnSystemEntered(run, firstVisit);
        Hacker.OnSystemEntered(run, firstVisit);
    }
}
