// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class LightsOut : Story
{
	[Id("blackout_thanks")] readonly Page blackoutThanks = new();
	[Id("blackout_dark")] readonly Page blackoutDark = new();
	[Id("lights_out.coil")] readonly PageResult coilResult = new();
	[Id("lights_out.crew")] readonly PageResult crewResult = new();
	[Id("lights_out.hide")] readonly PageResult hideResult = new();
	[Id("lights_out.leave")] readonly PageResult leaveResult = new();
	[Id("lights_out.refugees")] readonly PageResult refugeesResult = new();
	[Id("lights_out")] readonly Chain chain = new();
	[Id("lights_out.ore")] readonly Stage oreStage = new();
	[Id("lights_out.thanks")] readonly Stage thanksStage = new();
	[Id("lights_out.dark")] readonly Stage darkStage = new();
	[Id("lights_out.inspection")] readonly Stage inspectionStage = new();

	public override void Define()
	{
		blackoutThanks.Is(new()
		{
			Title = "Lights Out: Brandt's Thanks",
			Text = "The reactor hums again. Station master Brandt finds you on the dock, still in her welding suit. \"We owe you. Name it.\"",
			Choices =
			[
				new("Let us hide in your station's shadow for a while.")
				{
					Outcomes =
					[
						new() { Text = "\"Our sensors will see nothing. If anyone asks, you were never here.\"", Heat = -20f, Result = hideResult },
					],
				},
				new("A few hands. We are short of crew.")
				{
					Outcomes =
					[
						new() { Text = "Two of her engineers pack their bags. \"Better than waiting for the next shipment that never comes.\"", Crew = 2, Result = crewResult },
					],
				},
			],
		});
		blackoutDark.Is(new()
		{
			Title = "Lights Out: Dark Station",
			Text = "The reactor scrammed an hour ago. The station runs on emergency power, and families crowd the docks with everything they can carry.",
			Choices =
			[
				new("Take as many as you can.")
				{
					Outcomes =
					[
						new() { Text = "They fill your corridors. Some of them can work a repair tool. The corporation will hear about a ship full of refugees.", Crew = 2, Fame = 0.3f, Heat = 10f, Result = refugeesResult },
					],
				},
				new("Sell them coil for the backup generators.")
				{
					Cost = new() { Resources = [new(Game.Resources.Coil, 20, 5f)] },
					Outcomes =
					[
						new() { Text = "The backup generators cough to life. Brandt pays what she can.", Money = 0.6f, Result = coilResult },
					],
				},
				new("There is nothing you can do.")
				{
					Outcomes =
					[
						new() { Text = "You undock to the sound of the station's alarms.", Result = leaveResult },
					],
				},
			],
		});
		oreStage.Is(new()
		{
			Mission = Legacy.Mission("ChainMine"),
			Title = "Reactor Shielding",
			Text = "Bring iron to Ilse Brandt's station within 15 min.\nMine it or buy it.",
			Terms = new() { AcceptFee = 0f, FlatHeat = 0f, TrailWeight = 0.5f, InformantChance = 0f },
			Rows =
			[
				new() { On = StageResult.Success, Next = thanksStage, Story = "You brought Brandt's station the iron it needed." },
				new() { On = StageResult.Fail, Next = darkStage, Story = "The iron came too late for the station's reactor." },
			],
		});
		thanksStage.Is(new()
		{
			Page = blackoutThanks,
			Rows =
			[
				new() { OnPage = hideResult, Next = inspectionStage, Story = "Brandt's station hid your ship from the corporation." },
				new() { OnPage = crewResult, Story = "Two of Brandt's engineers joined your crew." },
			],
		});
		darkStage.Is(new()
		{
			Page = blackoutDark,
			Rows =
			[
				new() { OnPage = refugeesResult, Story = "You took refugees from Brandt's dark station." },
				new() { OnPage = coilResult, Story = "Your coil got Brandt's backup generators running.", Reputation = 1f },
				new() { OnPage = leaveResult, Story = "You left Brandt's station in the dark.", Reputation = -1f },
			],
		});
		inspectionStage.Is(new()
		{
			Mission = Legacy.Mission("ChainStationRaid"),
			Title = "Corporate Inspection",
			Text = "Destroy the corporate inspectors.\nThey left Brandt's station to hunt you, and they brought guns.",
			Where = StageWhere.Arrival,
			AfterSectors = 1,
			Rows =
			[
				new() { On = StageResult.Success, Story = "You scrapped the inspectors that hunted you from Brandt's station.", Effects = new() { Text = "Brandt's voice comes over an open channel: \"Free drinks for that crew. Forever.\"" }, Reputation = 2f },
				new() { On = StageResult.Fail, Story = "The inspectors from Brandt's station chased you off.", Effects = new() { Text = "The inspectors log your hull number before they leave.", Heat = 10f }, Reputation = -1f },
			],
		});
		chain.Is(new()
		{
			Title = "Lights Out",
			Stations = [StationKind.Trade],
			Stages = [oreStage, thanksStage, darkStage, inspectionStage],
		});
	}
}
