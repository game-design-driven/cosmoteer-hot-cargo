using HotCargo.Content;

/// <summary>Ambushes that several missions spring.</summary>
sealed class Ambush : Story
{
	/// <summary>Spec 40: the corporation springs a trap. Two hunters at sector tier + 1 come in next to the players.</summary>
	public static readonly Spawn Corporate = new();

	public override void Define()
	{
		Corporate.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Anchor = Anchor.Fleet,
			Distance = 1300,
			DistanceMax = 1800,
			Count = 2,
			SameAllegiance = true,
			StandardFame = true,
			Criteria = new() { TierOffset = 1, Tags = [Game.ShipTag("combat")] },
			// The corporation's hunters use the hunter AI and its tactics.
			Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 800, AcquireRange = 4000, UnacquireRange = 6000 },
		});
	}
}
