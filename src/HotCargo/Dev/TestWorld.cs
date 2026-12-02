using Cosmoteer.Game;

namespace HotCargo.Dev;

/// <summary>
/// Spec 1700: a single-player autotest world rolls no Hot Cargo board missions, unless its script has the line
/// "# missions: random". So a test that is not about missions does not depend on the mission odds of the release. Outside an
/// autotest, and in co-op sessions (a client runs another script), every gate stays open.
/// </summary>
static class TestWorld
{
    internal const string RandomMissionsLine = "# missions: random";

    /// <summary>Set by Autotest.Init from the script, before the first world generates.</summary>
    internal static bool RandomMissions;

    internal static bool MissionsOff(GameRoot? game) => Autotest.IsActive && !RandomMissions && game?.NetManager.IsMultiplayer != true;
}
