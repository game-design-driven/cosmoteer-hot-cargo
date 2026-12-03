using Cosmoteer;
using HotCargo.Core;

namespace HotCargo.Journey;

/// <summary>Entry point of the Journey area. Mod.Boot calls Register once at startup, before the game starts.</summary>
public static class JourneyArea
{
    /// <summary>NameKey of the Hot Cargo run map size in mod/journey/galaxy.rules.</summary>
    const string RunMapNameKey = "HotCargoJourney/MapSize";

    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) =>
        {
            require(t.Journey.RunSectorCount is >= 2 and <= 20, "Journey.RunSectorCount must be 2 to 20 (the start and the Buyer are 2 steps)");
            require(t.Journey.RewardScale > 0 && t.Journey.TechCostScale >= 0, "Journey.RewardScale must be above 0 and Journey.TechCostScale must not be negative");
            require(t.Journey.MissionMoneyScale > 0, "Journey.MissionMoneyScale must be above 0");
            require(t.Journey.FinalSectorTier is >= 2 and <= 16, "Journey.FinalSectorTier must be 2 to 16 (systems span 2 tiers more; the tier tables end at 18)");
        });
        Run.Hooks.SystemEntered += Buyer.OnSystemEntered;
        Run.Hooks.NewRunStarted += Buyer.OnNewRun;
        Run.Hooks.SetScore = Buyer.SetScore;
        RunMap.Register();
        Lockdown.Register();
        JourneyAutotest.Register();
    }

    /// <summary>Index of the Hot Cargo run map in the career map size list. Throws if the mod rules did not add it.</summary>
    public static int RunMapSizeIndex()
    {
        int i = Array.FindIndex(GameApp.Rules.CareerMode.MapSizes, m => m.NameKey.Key == RunMapNameKey);
        return i >= 0 ? i : throw new InvalidOperationException($"map size {RunMapNameKey} not found; is the Hot Cargo rules mod on?");
    }
}
