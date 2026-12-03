using HotCargo.Content;
using HotCargo.Core;

/// <summary>
/// Spec 1, 6: the mission in the players' log that points to the Buyer. The Journey area spawns the Buyer station (journey/buyer.rules)
/// and starts this mission through Slots.Journey.Buyer. It completes when a human ship reaches the Buyer; the sale wins the run.
/// </summary>
sealed class BuyerMission : Story
{
	[Id("buyer")] readonly Mission buyer = new();
	readonly Spawn station = new();
	readonly Step reach = new();

	public override void Define()
	{
		station.Is(Spawns.Existing(Game.Tag("hc_buyer")));
		reach.Is(Steps.Reach(Fleet.Any, station, radius: 1500).Line("Fly to the Buyer"));
		buyer.Is(new()
		{
			Offer = Offers.Slot(Slots.Journey.Buyer, Board.Stations),
			Title = "Deliver the tech to the Buyer",
			Text = "Sell the Buyer at least 1 tech to win the run.",
			Spawns = [station],
			Steps = [reach],
		});
	}
}
