using Cosmoteer.Game;
using Cosmoteer.Localization;
using Cosmoteer.Simulation;
using HotCargo.Core;
using HotCargo.Events;

namespace HotCargo.Friendly;

/// <summary>
/// Entry point of the Friendly area (spec 1360 and later): friendly encounters. Their pages are ship-carried events
/// (mission content in mod/content, spec 77); this area adds the C# outcome effects (EventRunner.Effects). Mod.Boot calls Register before the events load.
/// </summary>
public static class FriendlyArea
{
    public static void Register()
    {
        EventRunner.Effects.Add("join", Join.Apply);
        EventRunner.Effects.Add("apprentice", Apprentice.Apply);
        EventRunner.Effects.Add("leave", Leave);
        EventRunner.Effects.Add("halve_heat", HalveHeat);
        EventRunner.Effects.Add("debtor", Debtor.Apply);
        EventRunner.Effects.Add("wayfarers_leave", PayItForward.LeaveEffect);
        EventRunner.Effects.Add("troublemaker", Troublemaker.Apply);
        Scientist.Register();
        Run.Hooks.Tick += Troublemaker.OnTick;
        Run.Hooks.Tick += PayItForward.OnTick;
        Run.Hooks.SystemEntered += PayItForward.OnSystemEntered;
        Run.Hooks.Tick += Debtor.OnTick;
        Run.Hooks.SystemEntered += Debtor.OnSystemEntered;
        Run.Hooks.Tick += Apprentice.OnTick;
        Run.Hooks.SystemEntered += Apprentice.OnSystemEntered;
        FriendlyAutotest.Register();
    }

    /// <summary>
    /// Spec 1364: effect "leave". The page's carrier jumps out of the system after FriendlyTunables.LeaveDelaySeconds, with the
    /// Diplomacy leaving jump (vanilla FTL jump-out effect), and a chat line names it.
    /// </summary>
    internal static void Leave(Run run, SimRoot sim, int player, PendingEvent p, List<string> lines)
    {
        var id = p.Carrier ?? throw new InvalidDataException($"event {p.EventId}: Effect leave needs a Carrier");
        if (sim.Ships[id] is not { IsJunk: false } ship) return;
        ship.Tags?.Remove(EventHail.CarrierTag);
        run.State.Diplomacy.Leaving.Add(new Diplomacy.Leaving { Ship = id, Due = run.State.GameSeconds + run.T.Friendly.LeaveDelaySeconds });
        Ui.UxKit.ChatLine(run.Game, Text("LeavesFmt", ship.Metadata.XmlShipName));
        Log.Info($"friendly: {ship.Metadata.PlainShipName} leaves the system");
    }

    /// <summary>
    /// Spec 1366: effect "halve_heat". Heat × FriendlyTunables.RiddleHeatKeep (0.5). The heat bar shows the drop; a center message
    /// and a chat line name the old and new heat.
    /// </summary>
    static void HalveHeat(Run run, SimRoot sim, int player, PendingEvent p, List<string> lines)
    {
        float before = run.State.Heat;
        run.AddHeat(before * run.T.Friendly.RiddleHeatKeep - before, sim);
        string line = Text("HeatHalvedFmt", before.ToString("0"), run.State.Heat.ToString("0"));
        lines.Add(line);
        Say(run.Game, line);
        Log.Info($"friendly: riddle heat {before:0.0} -> {run.State.Heat:0.0}");
    }

    internal static string Text(string key, params object?[] args) => Strings.FormatText("HotCargoFriendly/" + key, args);

    /// <summary>UI only: every machine shows the same line in the center and in the chat.</summary>
    internal static void Say(GameRoot game, string xml)
    {
        Ui.UxKit.CenterText(game, xml);
        Ui.UxKit.ChatLine(game, xml);
    }
}
