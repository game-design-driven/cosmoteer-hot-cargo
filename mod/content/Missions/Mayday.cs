using HotCargo.Content;
using HotCargo.Core;
using HotCargo.Events;

/// <summary>
/// Spec 2430 to 2434: the Mayday, a live distress fight. The Missions area rolls it on arrival, picks the station that pays and spawns the
/// victim of that station's faction, tagged hc_mayday_victim for this start only, then starts the mission at the station
/// (Slots.Mayday.Distress). So the nearest station to the start is the one that pays. The attackers jump in next to the victim and want
/// it; the victim runs to the players.
/// </summary>
sealed class Mayday : Story
{
	[Id("mayday")] readonly Mission mayday = new();
	readonly Spawn station = new(), victim = new(), attackers = new();
	readonly Step defend = new(), pay = new();

	public override void Define()
	{
		station.Is(Spawns.Existing(Game.Tag("station")));
		victim.Is(Spawns.Existing(Game.Tag(HotCargo.Missions.Mayday.VictimTagName)));
		// Spec 2431: one hostile allegiance; the convoy raider tag makes them want the victim, which has the convoy freighter tag (spec 1885).
		attackers.Is(Spawns.Wave(t => Wave.Fixed(t.Missions.MaydayRaiders, 99, t.Missions.MaydayRaiderTierOffset, t.Missions.MaydayRaiderTags,
			t.Missions.MaydayRaiderDistanceMin, t.Missions.MaydayRaiderDistanceMax)) with { Tags = [Game.Tag(EscortRaiders.TagName)] });

		// Spec 2432: the fight goes on without the players when they leave, and the mission fails.
		defend.Is(Steps.Defend(victim, attackers).Line($"Save {Token.Ship(victim)}: {Token.Alive(attackers)} attackers left, hull {Token.Hull(victim)} %")
			.OnLeave(Leave.Fail)
			.OnStart(Outcomes.Spawn(attackers), Outcomes.Alert($"Mayday! {Token.Ship(victim)} is under attack"))
			.OnEnd(Outcomes.Chat($"{Token.Ship(victim)}: they are gone. Thank you! Our station has your pay."), Outcomes.Remember(MemoryKind.Rescued, victim)));

		pay.Is(Steps.CollectPayAt(station));

		mayday.Is(new()
		{
			Offer = Offers.Slot(Slots.Mayday.Distress, Board.Stations),
			Title = "Mayday",
			Text = "A civilian ship calls for help: raiders are on it. Fight them off before they kill it. Its people pay at their station.",
			Faction = Faction.OwnerOf(station),
			// Straight into the log, not offered: no contract fee, heat, trail or informant (spec 100).
			Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0, InformantChance = 0 },
			Spawns = [station, victim],
			Steps = [defend, pay],
			// Spec 2432: like a station rescue, rounded to the credit.
			Pay = [Pay.StandardMoney(t => t.Missions.MaydayMoneyFactor, round: 1), Pay.StandardFame(t => t.Missions.MaydayFameFactor)],
		});
	}
}
