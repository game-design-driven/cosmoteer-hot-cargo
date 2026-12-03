using HotCargo.Core;

namespace HotCargo.SharedChoice;

/// <summary>
/// Entry point of the SharedChoice area: co-op hover markers and votes on shared choice pages (spec 600 and later).
/// Other areas register their pages as an ISharedChoiceDomain and use SharedChoicePanel in their dialog.
/// </summary>
public static class SharedChoiceArea
{
    public static void Register()
    {
        Run.Hooks.GameStarted += run =>
        {
            Presence.Reset(run);
            ListenIn.Reset();
            SharedChoices.LastDecision = null;
        };
        Run.Hooks.Tick += SharedChoices.OnTick;
        Ui.CommsHail.SpeakerOf = ListenIn.SpeakerOf;
        Ui.CommsHail.IsVoting = SharedChoices.Voting;
        Ui.CommsHail.CreateSharedPanel = (run, domain, speaker) => new SharedChoicePanel(run, domain) { ListeningTo = speaker };
        SharedChoiceAutotest.Register();
    }
}
