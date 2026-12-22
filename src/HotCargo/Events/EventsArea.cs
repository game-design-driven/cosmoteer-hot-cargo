using HotCargo.Core;

namespace HotCargo.Events;

/// <summary>
/// Entry point of the Events area: FTL-style choice events (EVENTS.md).
/// Content: the pages in mod/content (spec 77), the content spawns (ships that outcomes spawn), sysgen_events.rules (signal POIs).
/// Money in events is in "event money units": 1 = the middle of the standard mission pay at the sector tier, with the reward factors.
/// </summary>
public static class EventsArea
{
    public static void Register()
    {
        EventShips.Register();
        ContentEffects.Tags.Add(EventHail.CarrierTag.ToString());
        // Spec 2351: the content mission rescue_tow finds the firing ship by this tag.
        ContentEffects.Tags.Add(RescueBeacon.TowedTag.ToString());
        Run.Hooks.GameStarted += run =>
        {
            MissionCargo.OnGameStarted(run);
            EventDialog.Reset();
            EventFramePatch.Reset();
            PatrolListen.Reset();
        };
        Run.Hooks.NewRunStarted += EventRunner.OnNewRun;
        Run.Hooks.SystemEntered += EventRunner.OnSystemEntered;
        Run.Hooks.Tick += EventRunner.OnTick;
        Run.Hooks.RunEnded += run => EventRunner.ClosePages(run, "the run ended");
        Run.Hooks.Tick += MissionCargo.OnTick;
        Run.Hooks.Tick += TracerBeacon.OnTick;
        Run.Hooks.Tick += PatrolListen.OnTick;
        Run.Hooks.Frame += PatrolListen.OnFrame;
        Run.Hooks.Tick += RescueBeacon.OnTick;
        OffBooks.Register();
        Memories.Register();
        Run.Hooks.SystemEntered += StationAttack.OnSystemEntered;
        Run.Hooks.Tick += StationAttack.OnTick;
        Hunters.HunterOrders.Overrides.Add(StationAttack.Override);
        ItemActions.Handlers.Add("rescue", new RescueBeacon.Handler());
        ItemActions.Handlers.Add("read_pattern", new HunterRecorder.Handler());
        Run.Hooks.NewRunStarted += Abandoned.OnNewRun;
        ToolkitHooks.ProtectedShips.Add(static ship => ship.HasTag(Abandoned.RelicTag));
        Ui.CommsHail.Providers.Add(new EventHailProvider());
        Run.Hooks.SystemEntered += Abandoned.OnSystemEntered;
        SharedChoice.SharedChoices.Register(EventsChoiceDomain.Instance);
        MultiChoice.MultiChoices.Register(EventsMultiDomain.Instance);
    }
}
