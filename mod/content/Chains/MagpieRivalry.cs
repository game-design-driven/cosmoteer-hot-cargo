// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class MagpieRivalry : Story
{
	[Id("magpies_parley")] readonly Page magpiesParley = new();
	[Id("magpies_gloat")] readonly Page magpiesGloat = new();
	[Id("magpies_favor")] readonly Page magpiesFavor = new();
	[Id("magpie_rivalry.buy")] readonly PageResult buyResult = new();
	[Id("magpie_rivalry.even")] readonly PageResult evenResult = new();
	[Id("magpie_rivalry.fight")] readonly PageResult fightResult = new();
	[Id("magpie_rivalry.partners")] readonly PageResult partnersResult = new();
	[Id("magpie_rivalry.truce")] readonly PageResult truceResult = new();
	[Id("magpie_rivalry.warn")] readonly PageResult warnResult = new();
	[Id("magpie_rivalry")] readonly Chain chain = new();
	[Id("magpie_rivalry.race")] readonly Stage raceStage = new();
	[Id("magpie_rivalry.parley")] readonly Stage parleyStage = new();
	[Id("magpie_rivalry.gloat")] readonly Stage gloatStage = new();
	[Id("magpie_rivalry.favor")] readonly Stage favorStage = new();
	[Id("magpie_rivalry.ambush")] readonly Stage ambushStage = new();

	public override void Define()
	{
		magpiesParley.Is(new()
		{
			Title = "The Magpies' Rivalry: Parley",
			Text = "Captain Rook hails you, grinning. \"Nobody beats my crew to a pod. Nobody. So, what now? We can stay out of each other's way, or we can make this a habit.\"",
			Choices =
			[
				new("Truce. This sector is big enough for two crews.")
				{
					Outcomes =
					[
						new() { Text = "\"Truce, then. I'll owe you one.\" She cuts the line before you can answer.", Result = truceResult },
					],
				},
				new("Stay out of my way, Rook.")
				{
					Outcomes =
					[
						new() { Text = "\"Big words for a ship that glows on every corporate scanner.\" But she turns away.", Result = warnResult },
					],
				},
			],
		});
		magpiesGloat.Is(new()
		{
			Title = "The Magpies' Rivalry: Rook's Offer",
			Text = "Captain Rook hails you from the pod's wreck. \"Too slow. But I'm in a generous mood: you can buy these processors back. Or you can come and take them.\"",
			Choices =
			[
				new("Pay her price.")
				{
					Cost = new() { Money = 0.5f },
					Outcomes =
					[
						new() { Text = "\"Pleasure doing business.\" A crate of processors drifts toward your hull.", Resources = [new(Game.Resources.Processor, 3)], Result = buyResult },
					],
				},
				new("Come and take them.")
				{
					Outcomes =
					[
						new() { Text = "\"I hoped you would say that.\" Her ships turn toward you.", Result = fightResult },
					],
				},
			],
		});
		magpiesFavor.Is(new()
		{
			Title = "The Magpies' Rivalry: Rook Calls In",
			Text = "A short-range burst on a Magpie frequency: \"Rook here. A hunter pack waits at the next gate, and they have your hull number. Consider us even.\"",
			Choices =
			[
				new("Take the warning and change course.")
				{
					Outcomes =
					[
						new() { Text = "You plot around the gate. The hunters wait for a ship that never comes.", Heat = -15f, Result = evenResult },
					],
				},
				new("Offer her a cut to feed them a false trail.")
				{
					Cost = new() { Money = 0.3f },
					Outcomes =
					[
						new() { Text = "\"Now we're talking.\" A Magpie ship broadcasts your transponder code three systems away.", Heat = -30f, Result = partnersResult },
					],
				},
			],
		});
		raceStage.Is(new()
		{
			Mission = Legacy.Mission("ChainSalvageRace"),
			Title = "Salvage Race",
			Text = "Haul 3 processors from the corporate pod to the station.\nRook's Magpies race you for it.",
			Terms = new() { FlatHeat = 2f, TrailWeight = 1f, RivalGroup = "magpies", InformantChance = 0f },
			Rows =
			[
				new() { On = StageResult.Success, Next = parleyStage, Story = "You beat the Magpies to a corporate pod." },
				new() { On = StageResult.Fail, Next = gloatStage, Story = "The Magpies got to the pod first." },
			],
		});
		parleyStage.Is(new()
		{
			Page = magpiesParley,
			Rows =
			[
				new() { OnPage = truceResult, Next = favorStage, Story = "You and Rook agreed to stay out of each other's way." },
				new() { OnPage = warnResult, Story = "You told Rook to keep her distance.", Effects = new() { Fame = 0.3f } },
			],
		});
		gloatStage.Is(new()
		{
			Page = magpiesGloat,
			Rows =
			[
				new() { OnPage = buyResult, Story = "You bought your processors back from Rook." },
				new() { OnPage = fightResult, Next = ambushStage, Story = "You went after Rook's ships." },
			],
		});
		favorStage.Is(new()
		{
			Page = magpiesFavor,
			Where = StageWhere.Arrival,
			AfterSectors = 1,
			Rows =
			[
				new() { OnPage = evenResult, Story = "Rook warned you about a hunter pack. You are even." },
				new() { OnPage = partnersResult, Story = "Rook took a cut and fed the hunters a false trail." },
			],
		});
		ambushStage.Is(new()
		{
			Mission = Legacy.Mission("ChainAmbush"),
			Title = "Take It Back",
			Text = "Destroy Rook's ships.\nYour processors drift out of the wreck: pick them up.",
			Where = StageWhere.Arrival,
			AfterSectors = 0,
			Rows =
			[
				new() { On = StageResult.Success, Story = "Rook's Magpies are scrap.", Effects = new() { Text = "Rook's last ship spins away, venting air. Your processors drift out of her hold.", Resources = [new(Game.Resources.Processor, 3)], Fame = 0.3f, DropNear = Game.Tags.HcChEnemy } },
				new() { On = StageResult.Fail, Story = "Rook kept the processors and her ships." },
			],
		});
		chain.Is(new()
		{
			Title = "The Magpies' Rivalry",
			Stages = [raceStage, parleyStage, gloatStage, favorStage, ambushStage],
		});
	}
}
