using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;
using Slots = HotCargo.Core.Slots;

sealed class StationAttack : Story
{
	[Id("station_attack")] readonly Page stationAttack = new();

	public override void Define()
	{
		stationAttack.Is(new()
		{
			Slot = Slots.StationAttack.Hail,
			MaxPerRun = 0,
			Title = "Station Under Attack",
			Text = "The station hails on every channel. \"Raiders! They hit our hull and they will not stop. Drive them off and we pay you well. If you stay out of it, keep clear of their guns, and mind your fire: a shot that hits the station counts against you.\"",
			Choices =
			[
				new("Understood.")
				{
					Outcomes =
					[
						new() { Text = "The station's guns open up on the raiders." },
					],
				},
			],
		});
	}
}
