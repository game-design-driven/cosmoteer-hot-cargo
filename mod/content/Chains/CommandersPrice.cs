// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CommandersPrice : Story
{
	[Id("navy_offer")] readonly Page navyOffer = new();
	[Id("commanders_price.bribe")] readonly PageResult bribeResult = new();
	[Id("commanders_price.job")] readonly PageResult jobResult = new();
	[Id("commanders_price.refuse")] readonly PageResult refuseResult = new();
	[Id("commanders_price")] readonly Chain chain = new();
	[Id("commanders_price.patrol")] readonly Stage patrolStage = new();
	[Id("commanders_price.offer")] readonly Stage offerStage = new();
	[Id("commanders_price.convoy")] readonly Stage convoyStage = new();
	[Id("commanders_price.reported")] readonly Stage reportedStage = new();

	public override void Define()
	{
		navyOffer.Is(new()
		{
			Title = "The Commander's Price",
			Text = "Commander Hale closes the door behind you. \"The corporation sent us your hull number. Every navy station in the sector has it. I can lose the request. It will cost you.\"",
			Choices =
			[
				new("Name the price.")
				{
					Cost = new() { Money = 1f },
					Outcomes =
					[
						new() { Text = "\"Pleasure doing business.\" She deletes a file while you watch.", Heat = -25f, Result = bribeResult },
					],
				},
				new("I could do another job for you instead.")
				{
					Outcomes =
					[
						new() { Text = "\"I hoped you would say that. I have a tender that needs an escort.\"", Result = jobResult },
					],
				},
				new("I don't pay for threats.")
				{
					Outcomes =
					[
						new() { Text = "\"Your choice.\" She is already reaching for her comms.", Result = refuseResult },
					],
				},
			],
		});
		patrolStage.Is(new()
		{
			Mission = Legacy.Mission("ChainClearRaiders"),
			Title = "Clear the Lane",
			Text = "Clear the raiders from Commander Hale's approach lane.",
			Terms = new() { AcceptFee = 0f, FlatHeat = 4f, TrailWeight = 1f, InformantChance = 0.05f },
			Rows =
			[
				new() { On = StageResult.Success, Next = offerStage, Story = "You cleared Commander Hale's approach lane." },
				new() { On = StageResult.Fail, Story = "You left Hale's raiders where they were.", Reputation = -0.5f },
			],
		});
		offerStage.Is(new()
		{
			Page = navyOffer,
			Rows =
			[
				new() { OnPage = bribeResult, Story = "You paid Hale to lose the corporation's request." },
				new() { OnPage = jobResult, Next = convoyStage, Story = "You agreed to one more job for Hale." },
				new() { OnPage = refuseResult, Next = reportedStage, Story = "You refused Hale's price.", Reputation = -1f },
			],
		});
		convoyStage.Is(new()
		{
			Mission = Legacy.Mission("ChainEscort"),
			Title = "Navy Tender",
			Text = "Escort Hale's supply tender to the outer jump point.\nRaiders watch the route.",
			Terms = new() { AcceptFee = 0f, FlatHeat = 0f, TrailWeight = 0.5f, InformantChance = 0f },
			Rows =
			[
				new() { On = StageResult.Success, Story = "You saw Hale's tender through. The corporate request is gone.", Effects = new() { Text = "Hale deletes the request while you watch. \"We never met.\"", Heat = -30f }, Reputation = 1f },
				new() { On = StageResult.Lost, Story = "Hale's tender burned, and she remembers names.", Effects = new() { Text = "Hale forwards the corporate request after all, with a note of her own.", Heat = 15f }, Reputation = -1.5f },
				new() { On = StageResult.Fail, Story = "You abandoned Hale's tender.", Effects = new() { Heat = 10f }, Reputation = -1f },
			],
		});
		reportedStage.Is(new()
		{
			Mission = Legacy.Mission("ChainStationRaid"),
			Title = "Hale's Report",
			Text = "Destroy the hunter team.\nHale sold your hull number, and they found you.",
			Where = StageWhere.Arrival,
			AfterSectors = 1,
			Rows =
			[
				new() { On = StageResult.Success, Story = "Hale's hunters are scrap.", Effects = new() { Text = "Hale does not hail you this time.", Fame = 0.3f } },
				new() { On = StageResult.Fail, Story = "Hale's hunters chased you off.", Effects = new() { Heat = 10f } },
			],
		});
		chain.Is(new()
		{
			Title = "The Commander's Price",
			Stations = [StationKind.Military],
			Stages = [patrolStage, offerStage, convoyStage, reportedStage],
		});
	}
}
