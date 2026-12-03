using Cosmoteer.Game;
using HotCargo.Core;

namespace HotCargo.Missions.Mechanics;

/// <summary>
/// Entry point of the mechanics missions (spec 130 to 139). The missions are content (mod/content/Missions); this area keeps the
/// mechanics tunables, the leave dialog (spec 141), and the miner (spec 1860).
/// </summary>
public static class MechanicsArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, _) => MechanicsTunables.Validate(t.Mechanics));
        MechanicsAutotest.Register();
    }

    /// <summary>
    /// Mechanics tunables for code that runs in a game. Without an active run (the first system of a new career generates before
    /// the run starts) it uses the defaults: in co-op each machine can have a different tunables file, and a file value here would desync
    /// system generation. Limit: a tuned spawn chance does not apply to the first system. Revisit if Core shares the host's tunables before the run starts.
    /// </summary>
    internal static MechanicsTunables TunablesFor(GameRoot? game) =>
        Run.Current is { } run && run.Game == game ? run.T.Mechanics : Defaults;

    static readonly MechanicsTunables Defaults = new();
}
