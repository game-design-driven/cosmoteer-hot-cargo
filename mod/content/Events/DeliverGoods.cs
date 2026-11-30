// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class DeliverGoods : Story
{
	[Id("deliver_goods")] readonly Page deliverGoods = new();

	public override void Define()
	{
		deliverGoods.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Contact,
			HailLine = "Hand over the delivery.",
			MaxPerRun = 0,
			Title = "Delivery",
			Text = "The dock master checks the manifest. \"Unload what you brought. We pay for what we get.\"",
			Options =
			[
				new("Unload")
				{
					Pay = PayKind.Resource,
					HandOverResource = true,
					Sure = true,
				},
			],
			Choices =
			[
				new("Hand it over.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "The cargo goes over. Once the delivery is complete, the pay waits at the station.", HandOver = true },
					],
				},
				new("Not yet.")
				{
					Outcomes =
					[
						new() { Text = "\"We'll be here.\"" },
					],
				},
			],
		});
	}
}
