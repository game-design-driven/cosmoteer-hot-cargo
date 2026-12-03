using System.Globalization;
using HotCargo.Dev;

namespace HotCargo.Storyteller;

/// <summary>Autotest commands and fields for the Storyteller area (spec 1720 to 1732).</summary>
internal static class StorytellerAutotest
{
    internal static void Register()
    {
        // story_set <field> <value>: sets one Storyteller tunable for this run. story_adapt <minutes>: sets the adapt minutes (sim state:
        // use "mp" in co-op). Fields: story_adapt, story_pressure (×1000, rounded), story_ships_lost (this visit).
        Autotest.Commands["story_set"] = arg => Autotest.SetField(Autotest.RequireRun().T.Storyteller, arg);
        Autotest.Commands["story_adapt"] = arg => Autotest.RequireRun().State.Storyteller.AdaptMinutes = float.Parse(arg, CultureInfo.InvariantCulture);
        Autotest.Fields["story_adapt"] = () => Autotest.RequireRun().State.Storyteller.AdaptMinutes;
        Autotest.Fields["story_pressure"] = () => Math.Round(StorytellerArea.Pressure(Autotest.RequireRun()) * 1000);
        Autotest.Fields["story_last_mix"] = () => Math.Round(Pursuit.Director.LastMix * 1000);
        Autotest.Fields["story_ships_lost"] = () => Autotest.RequireRun().State.Storyteller.VisitShipsLost;
        // story_lose_ship: the newest human ship that is not the first one leaves the sim, as if destroyed (a test of spec 1723).
        Autotest.Commands["story_lose_ship"] = _ =>
        {
            var sim = Autotest.RequireRun().Game.Sim;
            var ships = sim.Ships.HumanPlayerSignificantShips.OrderBy(x => x.UniqueID).ToList();
            if (ships.Count < 2) throw new InvalidOperationException("story_lose_ship needs a second human ship (aiplayership)");
            var ship = ships[^1];
            Log.Info($"AUTOTEST story_lose_ship: {ship.Metadata.PlainShipName} leaves the sim");
            sim.Ships.Remove(ship, dispose: true, handleLostShip: false);
        };
    }
}
