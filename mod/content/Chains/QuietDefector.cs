// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class QuietDefector : Story
{
	[Id("defector_debrief")] readonly Page defectorDebrief = new();
	[Id("defector_insider")] readonly Page defectorInsider = new();
	[Id("quiet_defector.aboard")] readonly PageResult aboardResult = new();
	[Id("quiet_defector.navy")] readonly PageResult navyResult = new();
	[Id("quiet_defector.raid")] readonly PageResult raidResult = new();
	[Id("quiet_defector.slip")] readonly PageResult slipResult = new();
	[Id("quiet_defector.sold")] readonly PageResult soldResult = new();
	[Id("quiet_defector")] readonly Chain chain = new();
	[Id("quiet_defector.extract")] readonly Stage extractStage = new();
	[Id("quiet_defector.debrief")] readonly Stage debriefStage = new();
	[Id("quiet_defector.insider")] readonly Stage insiderStage = new();
	[Id("quiet_defector.depot")] readonly Stage depotStage = new();
	[Id("quiet_defector.vengeance")] readonly Stage vengeanceStage = new();

	public override void Define()
	{
		defectorDebrief.Is(new()
		{
			Title = "The Quiet Defector: Debrief",
			Text = "Sabine Okafor drinks your coffee like she has not had any in a year. \"I ran supply schedules for the hunter fleets. Every patrol, every depot. What happens to me now is your call.\"",
			Choices =
			[
				new("Welcome aboard. We can use someone who knows their schedules.")
				{
					Outcomes =
					[
						new() { Text = "She keeps her bunk and takes a terminal. Within an hour she routes your transponder through three dead relays.", Heat = -10f, Result = aboardResult },
					],
				},
				new("The station's navy will want to talk to you.")
				{
					Outcomes =
					[
						new() { Text = "Navy officers escort her off with polite smiles. The station commander sends thanks and a purse.", CrewLeaves = 1, Money = 0.5f, Result = navyResult },
					],
				},
				new("The corporation pays well for its runaways.")
				{
					Outcomes =
					[
						new() { Text = "The corporate liaison is very grateful, and the hunters get new orders. Okafor does not look at you as they take her.", CrewLeaves = 1, Money = 1.5f, Heat = -20f, Result = soldResult },
					],
				},
			],
		});
		defectorInsider.Is(new()
		{
			Title = "The Quiet Defector: Old Schedules",
			Text = "Okafor leans over the nav table. \"This system has a corporate supply depot: two platforms and a guard. It also has a blind spot in the long-range scanners, if we move now.\"",
			Choices =
			[
				new("Hit the depot.")
				{
					Outcomes =
					[
						new() { Text = "\"Thought you'd say that.\" She marks the depot on your map.", Result = raidResult },
					],
				},
				new("Use the blind spot.")
				{
					Outcomes =
					[
						new() { Text = "You slip through the gap in the scanner net. Somewhere, a hunter captain loses your trail.", Heat = -25f, Result = slipResult },
					],
				},
			],
		});
		extractStage.Is(new()
		{
			Mission = Legacy.Mission("ChainExtraction"),
			Title = "Extraction",
			Text = "Destroy the escorts of the transport that carries Sabine Okafor, within 7 min.\nThen hail the transport and bring her aboard.",
			Terms = new() { AcceptFee = 0.3f, FlatHeat = 8f, TrailWeight = 1.5f, InformantChance = 0.1f },
			Rows =
			[
				new() { On = StageResult.Success, Next = debriefStage, Story = "You pulled Sabine Okafor off a corporate transport.", Effects = new() { Text = "Okafor watches the empty transport drift away. Her hands have not stopped shaking." } },
				new() { On = StageResult.Lost, Story = "The transport broke apart with Okafor aboard.", Effects = new() { Text = "The transport's reactor goes, and Okafor with it. The corporation will call it piracy.", Heat = 10f }, Reputation = -0.5f },
				new() { On = StageResult.Timeout, Story = "Okafor's escorts called it in, and the window closed.", Effects = new() { Text = "The transport jumps out with its escorts. A corporate alert follows you.", Heat = 15f } },
				new() { On = StageResult.Fail, Story = "You never went for Okafor." },
			],
		});
		debriefStage.Is(new()
		{
			Page = defectorDebrief,
			Rows =
			[
				new() { OnPage = aboardResult, Next = insiderStage, Story = "Okafor joined your crew." },
				new() { OnPage = navyResult, Story = "You handed Okafor to the station's navy.", Reputation = 1.5f },
				new() { OnPage = soldResult, Next = vengeanceStage, Story = "You sold Okafor back to the corporation." },
			],
		});
		insiderStage.Is(new()
		{
			Page = defectorInsider,
			Where = StageWhere.Arrival,
			AfterSectors = 1,
			Rows =
			[
				new() { OnPage = raidResult, Next = depotStage },
				new() { OnPage = slipResult, Story = "Okafor slipped you through a gap in the scanner net." },
			],
		});
		depotStage.Is(new()
		{
			Mission = Legacy.Mission("ChainDepot"),
			Title = "Okafor's Depot",
			Text = "Destroy the corporate supply depot and its guards.\nA tech crate drifts out of the wreck: pick it up.",
			Where = StageWhere.Arrival,
			AfterSectors = 0,
			Rows =
			[
				new() { On = StageResult.Success, Story = "You burned a corporate depot on Okafor's tip.", Effects = new() { Text = "A crate drifts out of the depot's wreckage. It has the same tags as the ones in your vault.", Tech = 1, DropNear = Game.Tags.HcChEnemy } },
				new() { On = StageResult.Fail, Story = "The depot held." },
			],
		});
		vengeanceStage.Is(new()
		{
			Mission = Legacy.Mission("ChainAmbush"),
			Title = "Okafor's Friends",
			Text = "Destroy Okafor's friends from the fleet.\nThey know who sold her.",
			Where = StageWhere.Arrival,
			AfterSectors = 2,
			Rows =
			[
				new() { On = StageResult.Success, Story = "Okafor's friends will not try again.", Effects = new() { Text = "The last of them goes dark. Nobody claims the bodies.", Fame = 0.3f } },
				new() { On = StageResult.Fail, Story = "Okafor's friends got their revenge.", Effects = new() { Text = "They leave you a message on every buoy: your hull number and a corporate reward code.", Heat = 10f } },
			],
		});
		chain.Is(new()
		{
			Title = "The Quiet Defector",
			Stages = [extractStage, debriefStage, insiderStage, depotStage, vengeanceStage],
		});
	}
}
