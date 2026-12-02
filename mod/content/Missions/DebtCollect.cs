using HotCargo.Content;
using HotCargo.Core;

/// <summary>
/// Spec 1422: Collect a Debt. While the players owe a faction, the Debt area offers it once in each system at a trade station of the
/// lender (Slots.Debt.Collect). A debtor ship waits away from the station; defeat it, by kill or by its surrender. The money pays the
/// debt (spec 1420).
/// </summary>
sealed class DebtCollect : Story
{
	[Id("debt_collect")] readonly Mission collect = new();
	readonly Spawn debtor = new(), area = new();
	readonly Step defeat = new();

	public override void Define()
	{
		// A combat ship of the sector tier - 1 on its own hostile side, 3,000 to 7,000 from the station (spec 1422).
		debtor.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Distance = 3000,
			DistanceMax = 7000,
			AwayFrom = [(Game.Tag("sun"), 5250), (Game.Tag("station"), 2500)],
			AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
			StandardFame = true,
			Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
			// 0.9 is the vanilla default surrender chance (ai_common.rules): the debtor may give up.
			Ai = new(Game.ShipAi("Normal")) { SurrenderChance = 0.9f, PatrolRadius = 600, AcquireRange = 2500, UnacquireRange = 3500 },
			Children = [area],
		});
		area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1500, MarkerVisibility.FogOnly) with { RemoveWith = debtor });
		defeat.Is(Steps.Defeat(debtor, area) with { Surrender = true });
		collect.Is(new()
		{
			Offer = Offers.BoardSlot(Slots.Debt.Collect, Board.Bounties, Station.Trade),
			Title = "Collect a Debt",
			Text = $"Defeat the debtor in the {Token.MissionSystem} system.\nThe pay goes off your own debt.",
			// The lender: the Debt area offers the job only at the lender's own trade station.
			Faction = Faction.OfferStationOnly,
			// Spec 100: the lender's own job, no fee, a little noise.
			Terms = new() { AcceptFee = 0, FlatHeat = 2, InformantChance = 0 },
			Spawns = [debtor],
			Steps = [defeat, Steps.CollectPay],
			// Spec 1422: CollectRewardFactor times a standard mission's money, and a standard mission's fame.
			Pay = [Pay.StandardMoney(t => t.Debt.CollectRewardFactor), Pay.StandardFame(1)],
		});
	}
}
