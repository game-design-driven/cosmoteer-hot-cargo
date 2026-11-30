// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class BlackBox : Story
{
	[Id("blackbox_playback")] readonly Page blackboxPlayback = new();
	[Id("blackbox_routes")] readonly Page blackboxRoutes = new();
	[Id("black_box.deal")] readonly PageResult dealResult = new();
	[Id("black_box.hit")] readonly PageResult hitResult = new();
	[Id("black_box.routes")] readonly PageResult routesResult = new();
	[Id("black_box.slip")] readonly PageResult slipResult = new();
	[Id("black_box.sold")] readonly PageResult soldResult = new();
	[Id("black_box.trap")] readonly PageResult trapResult = new();
	[Id("black_box")] readonly Chain chain = new();
	[Id("black_box.recorder")] readonly Stage recorderStage = new();
	[Id("black_box.playback")] readonly Stage playbackStage = new();
	[Id("black_box.routes")] readonly Stage routesStage = new();
	[Id("black_box.courier")] readonly Stage courierStage = new();
	[Id("black_box.sting")] readonly Stage stingStage = new();

	public override void Define()
	{
		// Playtest 2026-11-23: about half the chain's mission pay (2.5 standard missions; about 12,500 at tier 1 on a 200 % money
		// difficulty). The button shows the amount (spec 2270).
		blackboxPlayback.Is(new()
		{
			Title = "The Black Box: Playback",
			Text = "Your navigator's copy of the recorder plays on your screen: patrol routes, rendezvous points and a courier schedule. The broker already asks a price for the copy.",
			Choices =
			[
				new("Sell the copy to the broker.")
				{
					Outcomes =
					[
						new() { Text = "The broker pays without haggling, which tells you it was worth more.", Money = 2.5f, Result = soldResult },
					],
				},
				new("Keep the routes and plan around the hunters.")
				{
					Outcomes =
					[
						new() { Text = "Your navigator copies every route into the charts.", Heat = -15f, Result = routesResult },
					],
				},
				new("Offer the copy to the corporation for a lighter trail.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 40f, Text = "A corporate clerk takes the deal. Your trail goes cold, for now.", Heat = -30f, Result = dealResult },
						new() { Weight = 60f, WeightPerHeat = 0.3f, Text = "They agree to meet in the next system. They agree very quickly.", Result = trapResult },
					],
				},
			],
		});
		blackboxRoutes.Is(new()
		{
			Title = "The Black Box: Courier Schedule",
			Text = "The recorder was right: a corporate courier is due in this system with a light escort and prototype parts in its hold.",
			Choices =
			[
				new("Hit the courier.")
				{
					Outcomes =
					[
						new() { Text = "Your gunners start picking targets. The courier itself stays off the list.", Result = hitResult },
					],
				},
				new("Let it pass, and use the routes to stay hidden.")
				{
					Outcomes =
					[
						new() { Text = "You hold position behind a moon while the courier and its escort pass.", Heat = -15f, Result = slipResult },
					],
				},
			],
		});
		recorderStage.Is(new()
		{
			Mission = Legacy.Mission("ChainBlackBox"),
			Title = "The Black Box",
			Text = "Salvage the flight recorder from a dead corporate hunter, and bring it to the broker.\nA security drone guards the wreck, one tier tougher.",
			Terms = new() { AcceptFee = 0.2f, FlatHeat = 5f, TrailWeight = 1f, InformantChance = 0.1f },
			Rows =
			[
				new() { On = StageResult.Success, Next = playbackStage, Story = "You took a hunter's flight recorder from under its drone." },
				new() { On = StageResult.Fail, Story = "The drone kept its wreck." },
			],
		});
		playbackStage.Is(new()
		{
			Page = blackboxPlayback,
			Rows =
			[
				new() { OnPage = soldResult, Story = "You sold the recorder to the station's broker." },
				new() { OnPage = routesResult, Next = routesStage, Story = "You kept the hunter routes from the recorder." },
				new() { OnPage = dealResult, Story = "The corporation took the recorder back and lost your trail." },
				new() { OnPage = trapResult, Next = stingStage, Story = "You offered the recorder back to the corporation." },
			],
		});
		routesStage.Is(new()
		{
			Page = blackboxRoutes,
			Where = StageWhere.Arrival,
			AfterSectors = 1,
			Rows =
			[
				new() { OnPage = hitResult, Next = courierStage },
				new() { OnPage = slipResult, Story = "The recorder's routes kept you clear of the hunters." },
			],
		});
		courierStage.Is(new()
		{
			Mission = Legacy.Mission("ChainCourierHit"),
			Title = "Courier Run",
			Text = "Destroy the corporate courier's escorts. Keep the courier whole.\nIts crew then pushes the cargo out: pick it up.",
			Where = StageWhere.Arrival,
			AfterSectors = 0,
			Rows =
			[
				new() { On = StageResult.Success, Story = "You took a corporate courier's prototype cargo.", Effects = new() { Text = "The courier's crew pushes a crate out of the airlock. It carries the same tags as yours.", Tech = 1, DropNear = Game.Tags.HcChCargo } },
				new() { On = StageResult.Lost, Story = "The courier broke apart, cargo and all.", Effects = new() { Text = "The courier's reactor takes the cargo with it.", Heat = 5f } },
				new() { On = StageResult.Fail, Story = "The courier got away." },
			],
		});
		stingStage.Is(new()
		{
			Mission = Legacy.Mission("ChainAmbush"),
			Title = "The Sting",
			Text = "Destroy the corporate ships at the meeting point.\nThey came for the recorder, not to talk.",
			Where = StageWhere.Arrival,
			AfterSectors = 1,
			Rows =
			[
				new() { On = StageResult.Success, Story = "You fought your way out of the corporation's sting.", Effects = new() { Fame = 0.3f } },
				new() { On = StageResult.Fail, Story = "The corporation's sting worked.", Effects = new() { Heat = 15f } },
			],
		});
		chain.Is(new()
		{
			Title = "The Black Box",
			Stages = [recorderStage, playbackStage, routesStage, courierStage, stingStage],
		});
	}
}
