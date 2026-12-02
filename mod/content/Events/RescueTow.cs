using HotCargo.Content;
using HotCargo.Core;

/// <summary>
/// Spec 2351, 2352: the Rescue Beacon's tow. The beacon (C#, RescueBeacon) picks the nearest station that is not hostile to the firing ship,
/// tags that ship hc_rescue_towed for this start only, and starts this mission at the station. So the nearest trade station is that one.
/// The beacon's tug drags the ship; the mission completes when the ship arrives. No pay: the players pay the tug.
/// </summary>
sealed class RescueTow : Story
{
	[Id("rescue_tow")] readonly Mission rescue = new();
	readonly Spawn towed = new(), station = new();
	readonly Step tow = new();

	public override void Define()
	{
		towed.Is(Spawns.Existing(Game.Tag("hc_rescue_towed")));
		station.Is(Spawns.Existing(Game.Tag("trade_station")));
		// The ship has its own crew and drive; the role only names the arrival (spec 1877). The tug is the beacon's mechanic.
		tow.Is(Steps.Deliver(towed, station, Roles.DeadDrive).Line($"The tug tows {Token.Ship(towed)} to {Token.Ship(station)}"));
		rescue.Is(new()
		{
			Offer = Offers.Slot(Slots.Rescue.Tow, Board.Encounter),
			Title = "Rescue Tow",
			Text = "A tug tows your ship to the nearest friendly station. Keep the tug alive.",
			Faction = Faction.None,
			// Straight into the log, not offered: no contract fee, heat, trail or informant (spec 100).
			Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0, InformantChance = 0 },
			Spawns = [towed, station],
			Steps = [tow],
		});
	}
}
