// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

/// <summary>The spawners of mod/events/spawns.rules that pages name, until the spawns are content (spec 2697, batch 8).</summary>
sealed class EventSpawns : Story
{
	[Id("spawn_BountyHunters")] public static readonly Spawn BountyHunters = new();
	[Id("spawn_BrokenFreighter")] public static readonly Spawn BrokenFreighter = new();
	[Id("spawn_BrokerShip")] public static readonly Spawn BrokerShip = new();
	[Id("spawn_BuyerCourier")] public static readonly Spawn BuyerCourier = new();
	[Id("spawn_ConvoyLead")] public static readonly Spawn ConvoyLead = new();
	[Id("spawn_CorporatePatrol")] public static readonly Spawn CorporatePatrol = new();
	[Id("spawn_CustomsCutter")] public static readonly Spawn CustomsCutter = new();
	[Id("spawn_Drone")] public static readonly Spawn Drone = new();
	[Id("spawn_DryFreighter")] public static readonly Spawn DryFreighter = new();
	[Id("spawn_EscapePod")] public static readonly Spawn EscapePod = new();
	[Id("spawn_LabShip")] public static readonly Spawn LabShip = new();
	[Id("spawn_Magpies")] public static readonly Spawn Magpies = new();
	[Id("spawn_MagpiesReturn")] public static readonly Spawn MagpiesReturn = new();
	[Id("spawn_OddMerchant")] public static readonly Spawn OddMerchant = new();
	[Id("spawn_Raiders")] public static readonly Spawn Raiders = new();
	[Id("spawn_Recruit")] public static readonly Spawn Recruit = new();
	[Id("spawn_Returning")] public static readonly Spawn Returning = new();
	[Id("spawn_RiddleShip")] public static readonly Spawn RiddleShip = new();
	[Id("spawn_RookShip")] public static readonly Spawn RookShip = new();
	[Id("spawn_Siege")] public static readonly Spawn Siege = new();
	[Id("spawn_TollGuards")] public static readonly Spawn TollGuards = new();
	[Id("spawn_TollGunship")] public static readonly Spawn TollGunship = new();
	[Id("spawn_TowMission")] public static readonly Spawn TowMission = new();
	[Id("spawn_Trader")] public static readonly Spawn Trader = new();

	public override void Define()
	{
		BountyHunters.Is(Legacy.Spawn("events/spawns.rules", "BountyHunters"));
		BrokenFreighter.Is(Legacy.Spawn("events/spawns.rules", "BrokenFreighter"));
		BrokerShip.Is(Legacy.Spawn("events/spawns.rules", "BrokerShip"));
		BuyerCourier.Is(Legacy.Spawn("events/spawns.rules", "BuyerCourier"));
		ConvoyLead.Is(Legacy.Spawn("events/spawns.rules", "ConvoyLead"));
		CorporatePatrol.Is(Legacy.Spawn("events/spawns.rules", "CorporatePatrol"));
		CustomsCutter.Is(Legacy.Spawn("events/spawns.rules", "CustomsCutter"));
		Drone.Is(Legacy.Spawn("events/spawns.rules", "Drone"));
		DryFreighter.Is(Legacy.Spawn("events/spawns.rules", "DryFreighter"));
		EscapePod.Is(Legacy.Spawn("events/spawns.rules", "EscapePod"));
		LabShip.Is(Legacy.Spawn("events/spawns.rules", "LabShip"));
		Magpies.Is(Legacy.Spawn("events/spawns.rules", "Magpies"));
		MagpiesReturn.Is(Legacy.Spawn("events/spawns.rules", "MagpiesReturn"));
		OddMerchant.Is(Legacy.Spawn("events/spawns.rules", "OddMerchant"));
		Raiders.Is(Legacy.Spawn("events/spawns.rules", "Raiders"));
		Recruit.Is(Legacy.Spawn("events/spawns.rules", "Recruit"));
		Returning.Is(Legacy.Spawn("events/spawns.rules", "Returning"));
		RiddleShip.Is(Legacy.Spawn("events/spawns.rules", "RiddleShip"));
		RookShip.Is(Legacy.Spawn("events/spawns.rules", "RookShip"));
		Siege.Is(Legacy.Spawn("events/spawns.rules", "Siege"));
		TollGuards.Is(Legacy.Spawn("events/spawns.rules", "TollGuards"));
		TollGunship.Is(Legacy.Spawn("events/spawns.rules", "TollGunship"));
		TowMission.Is(Legacy.Spawn("events/spawns.rules", "TowMission"));
		Trader.Is(Legacy.Spawn("events/spawns.rules", "Trader"));
	}
}
