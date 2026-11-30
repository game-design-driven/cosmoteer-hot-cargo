// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class FenceLedger : Story
{
	[Id("fence_offer")] readonly Page fenceOffer = new();
	[Id("fence_standing")] readonly Page fenceStanding = new();
	[Id("fence_debt")] readonly Page fenceDebt = new();
	[Id("fence_ledger.account")] readonly PageResult accountResult = new();
	[Id("fence_ledger.closed")] readonly PageResult closedResult = new();
	[Id("fence_ledger.codes")] readonly PageResult codesResult = new();
	[Id("fence_ledger.crate")] readonly PageResult crateResult = new();
	[Id("fence_ledger.later")] readonly PageResult laterResult = new();
	[Id("fence_ledger.paid")] readonly PageResult paidResult = new();
	[Id("fence_ledger.pay")] readonly PageResult payResult = new();
	[Id("fence_ledger.refuse")] readonly PageResult refuseResult = new();
	[Id("fence_ledger.sold")] readonly PageResult soldResult = new();
	[Id("fence_ledger")] readonly Chain chain = new();
	[Id("fence_ledger.courier")] readonly Stage courierStage = new();
	[Id("fence_ledger.offer")] readonly Stage offerStage = new();
	[Id("fence_ledger.standing")] readonly Stage standingStage = new();
	[Id("fence_ledger.debt")] readonly Stage debtStage = new();
	[Id("fence_ledger.collectors")] readonly Stage collectorsStage = new();
	[Id("fence_ledger.account")] readonly ChainFlag accountFlag = new();

	public override void Define()
	{
		fenceOffer.Is(new()
		{
			Title = "The Fence's Ledger: Mara's Offer",
			Text = "Mara Quell's face fills the screen: older than her voice, with sharp eyes. \"You did right by me. Most people in your line of work don't. So: what do you want?\"",
			Choices =
			[
				new("Open an account. You buy my crates at a fair price whenever I dock.")
				{
					Outcomes =
					[
						new() { Text = "\"Done. The street price and a third on top, every visit. Don't make me regret it.\"", Result = accountResult },
					],
				},
				new("Clean transponder codes.")
				{
					Outcomes =
					[
						new() { Text = "She sends a chip and scrubs your last three jumps from the station logs. \"One use. The corporate checkpoints won't look twice.\"", Heat = -10f, SetFlags = [RunFlags.FakeCodes], Result = codesResult },
					],
				},
				new("Just pay me.")
				{
					Outcomes =
					[
						new() { Text = "\"Simple. I like simple.\" The credits arrive before the line closes.", Money = 0.8f, Result = paidResult },
					],
				},
			],
		});
		fenceStanding.Is(new()
		{
			Title = "The Fence's Ledger: Mara's Account",
			Text = "Mara's dock master waves you in. \"Your account is open. Same deal as always: the street price and a third on top.\"",
			Choices =
			[
				new("Sell one crate.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "The crate disappears into Mara's hold. The credits clear at once.", MoneyTech = 1.33f, Heat = -5f, Result = soldResult },
					],
				},
				new("Sell two crates.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 2 },
					Outcomes =
					[
						new() { Text = "Two crates, no questions. Mara's dock master whistles at the tags.", MoneyTech = 2.66f, Heat = -10f, Result = soldResult },
					],
				},
				new("Close the account.")
				{
					Outcomes =
					[
						new() { Text = "\"Pity. Fly safe.\"", Result = closedResult },
					],
				},
				new("Not today.")
				{
					Outcomes =
					[
						new() { Text = "\"The offer stands.\"", Result = laterResult },
					],
				},
			],
		});
		fenceDebt.Is(new()
		{
			Title = "The Fence's Ledger: Mara's Bill",
			Text = "\"That freighter carried a year of my work,\" Mara says. Her voice is very calm. \"You will pay for it. One way or another.\"",
			Choices =
			[
				new("Pay for the cargo.")
				{
					Cost = new() { Money = 1f },
					Outcomes =
					[
						new() { Text = "Mara counts it twice. \"We're square. Don't call me again.\"", Result = payResult },
					],
				},
				new("Pay in crates.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "Mara's eyes widen at the tags. \"Corporate stock. That covers it, and then some.\"", Money = 0.2f, Result = crateResult },
					],
				},
				new("Refuse.")
				{
					Outcomes =
					[
						new() { Text = "\"Then I sell your debt to someone less patient.\" The line goes dead.", Result = refuseResult },
					],
				},
			],
		});
		// A standing offer: the page opens on every visit until the players close the account.
		courierStage.Is(new()
		{
			Mission = Legacy.Mission("ChainEscort"),
			Title = "Quiet Freight",
			Text = "Escort Mara Quell's freighter to the outer jump point.\nThe route is watched.",
			Terms = new() { AcceptFee = 0f, FlatHeat = 3f, TrailWeight = 1f, InformantChance = 0.05f },
			Rows =
			[
				new() { On = StageResult.Success, Next = offerStage, Story = "You got Mara's freighter through.", Effects = new() { Text = "The freighter's captain sends a short message: \"Mara says thanks. She wants to talk.\"" } },
				new() { On = StageResult.Lost, Next = debtStage, Story = "Mara's freighter burned on your watch.", Effects = new() { Text = "The freighter is gone, and so is Mara's cargo. Your comms light up before the wreck stops glowing.", Heat = 5f } },
				new() { On = StageResult.Fail, Next = debtStage, Story = "You left Mara's freighter to fend for itself.", Effects = new() { Text = "Mara's freighter limps home alone. She is not pleased." } },
			],
		});
		offerStage.Is(new()
		{
			Page = fenceOffer,
			Rows =
			[
				new() { OnPage = accountResult, SetFlags = [accountFlag], Next = standingStage, Story = "Mara opened an account in your name." },
				new() { OnPage = codesResult, Story = "Mara paid you in clean transponder codes." },
				new() { OnPage = paidResult, Story = "Mara paid you and forgot your name." },
			],
		});
		standingStage.Is(new()
		{
			Page = fenceStanding,
			Rows =
			[
				new() { OnPage = soldResult, Next = standingStage },
				new() { OnPage = laterResult, Next = standingStage },
				new() { OnPage = closedResult, Story = "You closed your account with Mara." },
			],
		});
		debtStage.Is(new()
		{
			Page = fenceDebt,
			Rows =
			[
				new() { OnPage = payResult, Story = "You paid Mara for the lost cargo." },
				new() { OnPage = crateResult, Story = "You paid Mara in stolen crates." },
				new() { OnPage = refuseResult, Next = collectorsStage, Story = "You refused to pay Mara, and she sold your debt.", Reputation = -1f },
			],
		});
		collectorsStage.Is(new()
		{
			Mission = Legacy.Mission("ChainStationRaid"),
			Title = "Debt Collectors",
			Text = "Destroy the debt collectors.\nMara sold your debt, and they followed you here.",
			Where = StageWhere.Arrival,
			AfterSectors = 1,
			Rows =
			[
				new() { On = StageResult.Success, Story = "You scrapped Mara's collectors. Nobody else will buy that debt.", Effects = new() { Text = "The last collector breaks apart. The station's traffic control goes very quiet.", Fame = 0.3f } },
				new() { On = StageResult.Fail, Story = "Mara's collectors chased you out of the system.", Effects = new() { Text = "The collectors broadcast your hull number on every channel.", Heat = 10f } },
			],
		});
		chain.Is(new()
		{
			Title = "The Fence's Ledger",
			Stations = [StationKind.Trade],
			Stages = [courierStage, offerStage, standingStage, debtStage, collectorsStage],
		});
	}
}
