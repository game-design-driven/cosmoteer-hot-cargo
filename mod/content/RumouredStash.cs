using HotCargo.Content;

/// <summary>
/// Spec 970 to 976: a rumoured stash in open space. A trade station sells the rumour. The longer the players wait, the higher the chance
/// that the corporation found it first: then it is empty, or a trap.
/// </summary>
sealed class RumouredStash : Story
{
    [Id("rumoured_stash")] readonly Mission stash = new();
    readonly Spawn site = new();
    readonly Roll found = new(), tech = new();
    readonly Step find = new(), survive = new();

    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1200, MarkerVisibility.Hidden) with
        {
            // Spec 105: distances from the center and gaps scale with the system size.
            Distance = Dist.System(3000),
            DistanceMax = Dist.System(12000),
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(6000)), (Game.Tag("station"), Dist.Gap(4000)), (Game.Tag("bounty"), Dist.Gap(3000)), (DiscreetBounty.Target, Dist.Gap(5000))],
            AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
        });

        // Spec 971, 972: found first, then empty or an ambush by weight; else the loot.
        found.Is(new()
        {
            Chance = Chance.Grows(t => t.Stash.FoundFirstBase, t => t.Stash.FoundFirstPerMinute, t => t.Stash.FoundFirstMax),
            Hit =
            [
                new() { Weight = t => t.Stash.EmptyWeight, Text = "Empty. Someone got here first.", Do = [Outcomes.End(Result.Success, pay: false)] },
                new() { Weight = t => t.Stash.AmbushWeight, Text = "The corporation got here first. It's a trap!", Do = [Outcomes.Alarm(), Outcomes.Spawn(Ambush.Corporate), Outcomes.Then(survive)] },
            ],
            // Spec 973: the stash is a real cache ship with cargo; the mission pays twice a standard mission's fame and no money.
            Miss =
            [
                new()
                {
                    Text = "The stash is still here: a dark cache ship. Wreck it and tractor in its cargo.",
                    Do = [Outcomes.Pay(Pay.StandardFame(2)), Outcomes.SpawnLoot(Game.Hulk("stash_cache")), Outcomes.Roll(tech)],
                },
            ],
        });
        // Spec 973: the tech floats as a crate beside the cache.
        tech.Is(new()
        {
            Chance = Chance.Fixed(t => t.Stash.LootTechChance),
            Hit = [new() { Text = "A sealed tech case floats beside it.", Do = [Outcomes.TechCrate(t => t.Stash.LootTechUnits)] }],
        });

        // Spec 974: the line shows both chances, live.
        find.Is(Steps.Reach(Fleet.Any, site, radius: 1200)
            .Line($"Find the stash. Found first: {Token.ChanceOf(found)}. Tech: {Token.ChanceOf(tech)}.")
            .OnEnd(Outcomes.Roll(found)));
        survive.Is(Steps.Defeat(Ambush.Corporate)
            .Line($"Survive the ambush ({Token.Defeated(Ambush.Corporate)})")
            .OnLeave(Leave.EndWithoutPay));

        stash.Is(new()
        {
            Offer = Offers.Board(Board.Bounties, at: Station.Trade, chance: t => t.Stash.OfferChance),
            Title = "Rumoured Stash",
            Text = $"A drunk at the bar sells you coordinates in the {Token.MissionSystem} system: a smuggler's cache, contents unknown, maybe tech. Others heard the rumour too. Go now, or the corporation gets there first.",
            // Spec 100: the rumour costs a little, and a stash grab is quiet.
            Terms = new() { AcceptFee = 0.2f, FlatHeat = 2, InformantChance = 0 },
            Spawns = [site],
            // No CollectPay: the loot pays at the site, and the mission ends there whatever the players find. So a paid rumour has no
            // contract bonus to pay back (spec 102; user request, playtest 2026-11-30).
            Steps = [find],
        });
    }
}
