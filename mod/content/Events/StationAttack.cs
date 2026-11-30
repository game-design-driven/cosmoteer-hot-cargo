// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class StationAttack : Story
{
	[Id("station_attack")] readonly Page stationAttack = new();

	public override void Define()
	{
		stationAttack.Is(new()
		{
			MaxPerRun = 0,
			Title = "Mayday",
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
