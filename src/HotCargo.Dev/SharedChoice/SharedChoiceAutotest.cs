using System.Globalization;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Events;

namespace HotCargo.SharedChoice;

/// <summary>Autotest commands and fields for the SharedChoice area (spec 600+, 1131+).</summary>
internal static class SharedChoiceAutotest
{
    static int _presenceMark;
    static string? _reachTarget;

    static Run RequireRun() => Autotest.RequireRun();

    static int EventSerial() => RequireRun().State.Events.Pending?.Serial ?? throw new InvalidOperationException("no pending event");

    static void Send(SharedChoiceAction action, int option) =>
        RequireRun().Game.NetManager.EnqueueInput(new SharedChoiceInput(EventsChoiceDomain.Name, EventSerial(), action, option));

    internal static void Register()
    {
        Autotest.Commands["votemode"] = arg => RequireRun().Game.NetManager.EnqueueInput(SharedChoiceInput.SetVoteMode(arg == "on"));
        Autotest.Commands["vote"] = arg => Send(SharedChoiceAction.Vote, int.Parse(arg, CultureInfo.InvariantCulture) - 1);
        Autotest.Commands["unvote"] = _ => Send(SharedChoiceAction.Unvote, 0);
        Autotest.Commands["forcevote"] = _ => Send(SharedChoiceAction.Force, 0);
        Autotest.Commands["hover"] = arg => RequireRun().Test.PresenceForcedOption = arg == "off" ? null : int.Parse(arg, CultureInfo.InvariantCulture) - 1;
        Autotest.Commands["sc_reset"] = _ => SharedChoices.LastDecision = null;
        Autotest.Commands["sc_presence_mark"] = _ => _presenceMark = Presence.Sent;
        Autotest.Fields["sc_presence_sent"] = () => Presence.Sent - _presenceMark;
        Autotest.Commands["sc_set"] = arg => Autotest.SetField(RequireRun().T.SharedChoice, arg);

        Autotest.Fields["sc_votemode"] = () => RequireRun().State.SharedChoice.VoteMode ? 1 : 0;
        Autotest.Fields["sc_votes"] = () => RequireRun().State.SharedChoice.Box(EventsChoiceDomain.Name, EventSerial())?.Votes.Count ?? 0;
        Autotest.Fields["sc_hovers"] = () => Presence.Others(RequireRun(), EventsChoiceDomain.Name, EventSerial()).Count;
        Autotest.Fields["sc_hover_choice"] = () => Presence.Others(RequireRun(), EventsChoiceDomain.Name, EventSerial()).FirstOrDefault()?.Option + 1 ?? 0;
        Autotest.Fields["sc_decided_choice"] = () => SharedChoices.LastDecision?.Option + 1 ?? 0;
        AddListenAutotest();
        Autotest.Fields["sc_decided_reason"] = () => SharedChoices.LastDecision is { } d ? (int)d.Reason + 1 : 0;
    }

    static List<Cosmoteer.Modes.Career.Comms.CommDialogueTab> Tabs(bool listening)
    {
        ListenIn.Frame();
        var tabs = Ui.CommsHail.OpenTabs().Where(t => (ListenIn.SpeakerOf(t._window) is not null) == listening).ToList();
        if (!listening) foreach (var t in tabs) t.OnUpdatingUIState(null, EventArgs.Empty);
        return tabs;
    }

    static void Click(bool listening, string text)
    {
        string where = listening ? "listen window" : "own comms window";
        var tab = Tabs(listening).FirstOrDefault() ?? throw new InvalidOperationException($"no open {where}");
        var buttons = tab._currentDialogue?.Buttons ?? throw new InvalidOperationException($"the {where} shows no page");
        int index = buttons.FindIndex(b => EventView.Plain(b.Text).Contains(text, StringComparison.Ordinal));
        if (index < 0) throw new InvalidOperationException($"no button with '{text}' in the {where}; buttons: {string.Join(" | ", buttons.Select(b => EventView.Plain(b.Text)))}");
        if (!tab._dialogueButtonsBox.Children[index].SelfInputActive) throw new InvalidOperationException($"button '{text}' is disabled in the {where}");
        tab.ButtonPressed(index);
        Autotest.Wait(1);
    }

    static void AddListenAutotest()
    {
        Autotest.Commands["listen"] = arg => { ListenIn.Toggle(RequireRun(), int.Parse(arg, CultureInfo.InvariantCulture) - 1); ListenIn.Frame(); };
        Autotest.Commands["listen_click"] = text => Click(listening: true, text);
        Autotest.Commands["comms_click"] = text => Click(listening: false, text);
        Autotest.Fields["listen_hails"] = () => ListenIn.ShownCount;
        Autotest.Fields["listen_joins"] = () => ListenIn.JoinCount;
        Autotest.Fields["listen_channels"] = () => RequireRun().Game.Sim.Mode is Cosmoteer.Modes.Career.CareerSimModeManager m ? m.OpenComms.Values.Sum(c => c.Count) : 0;
        Autotest.Fields["listen_open"] = () => { ListenIn.Frame(); return ListenIn.OpenWindows().Count(); };
        Autotest.Fields["listen_vote_marks"] = () => Tabs(listening: true).Sum(t => SharedChoicePanel.VoteMarks(t._dialogueButtonsBox.Children));
        Autotest.Fields["comms_vote_marks"] = () => Tabs(listening: false).Sum(t => SharedChoicePanel.VoteMarks(t._dialogueButtonsBox.Children));
        Autotest.Commands["listen_target"] = arg => _reachTarget = arg.Trim();
        Autotest.Fields["listen_reach"] = () =>
        {
            var sim = RequireRun().Game.Sim;
            var mode = (Cosmoteer.Modes.Career.CareerSimModeManager)sim.Mode;
            var own = Autotest.ActingShip(sim);
            var target = _reachTarget switch
            {
                null => throw new InvalidOperationException("listen_target first"),
                "carrier" => RequireRun().State.Events.Pending?.Carrier is { } id ? sim.Ships[id] : null,
                var name => Diplomacy.DiplomacyAutotest.Target(name),
            };
            return own is not null && target is not null && mode.CanShipCallShip(own, target) && mode.WillShipAnswerCall(own, target) ? 1 : 0;
        };
        Autotest.Commands["listen_speak"] = _ =>
        {
            var run = RequireRun();
            var sim = run.Game.Sim;
            var carrier = run.State.Events.Pending?.Carrier is { } id ? sim.Ships[id] : null;
            var own = Autotest.ActingShip(sim) ?? throw new InvalidOperationException("no own ship");
            run.Game.Gui.FloatingWindows.AddChild(new Cosmoteer.Modes.Career.Comms.CommWindow(run.Game, own, carrier ?? throw new InvalidOperationException("no live event carrier")));
            Autotest.Wait(1);
        };
        Autotest.Commands["listen_log"] = _ =>
        {
            var run = RequireRun();
            var mode = (Cosmoteer.Modes.Career.CareerSimModeManager)run.Game.Sim.Mode;
            Log.Info($"AUTOTEST LISTEN player {run.Game.LocalPlayerIndex}: channels [{string.Join(", ", mode.OpenComms.SelectMany(kv => kv.Value.Select(c => $"{c.Metadata.PlainShipName} (player {c.Metadata.PlayerIndex}) to {kv.Key.Metadata.PlainShipName}")))}]; " +
                     $"hails {ListenIn.Hails(run).Count}, shown {ListenIn.ShownCount}; windows [" +
                     string.Join(", ", run.Game.Gui.FloatingWindows.Children.OfType<Cosmoteer.Modes.Career.Comms.CommWindow>().Select(w =>
                         $"{w.Caller.Metadata.PlainShipName} to {w.Callee.Metadata.PlainShipName}: call {mode.CanShipCallShip(w.Caller, w.Callee)} answer {mode.WillShipAnswerCall(w.Caller, w.Callee)} dialogue {w.Callee.AI?.WillProvideDialogue(w.Caller)} listen {ListenIn.SpeakerOf(w) is not null}")) + "]");
        };
        Autotest.Fields["listen_buttons_off"] = () => Tabs(listening: true).Sum(t => t._dialogueButtonsBox.Children.Count(b => !b.SelfInputActive));
    }
}
