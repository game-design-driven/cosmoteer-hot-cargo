using HotCargo.Core;

namespace HotCargo.Thieves;

/// <summary>
/// Entry point of the Thieves area (spec 1770 to 1799): pirate thieves that fight for the players' cargo, collect what spills and escape.
/// </summary>
public static class ThievesArea
{
    public static void Register()
    {
        // Spec 2600: content can name the thief of each tier (tag hc_thief, the tier of its design).
        Core.ShipDesigns.Add(() => Enumerable.Range(1, ThiefShip.TierCount)
            .Select(t => new Core.ShipDesigns.Design("Thief", $"hc_thief_{t}", "hc_thief", ThiefShip.Design(t), PerFaction: false)));
        Run.Hooks.SystemEntered += Thieves.OnSystemEntered;
        Run.Hooks.Tick += Thieves.OnTick;
        ThievesAutotest.Register();
    }
}
