using HotCargo.Content;
using HotCargo.Missions.Mechanics;

/// <summary>
/// Spec 137: an Ore Tender works its claim in an asteroid field. It mines the field's ore only while a ship of the players is near, raider
/// waves come at shares of the ore goal and go for the barge, and the job is done when the goal is in the hold and every raider is dead.
/// The barge dies: the mission fails. The players can leave early for the share of the ore that is in (spec 141).
/// </summary>
sealed class ClaimJumpers : Story
{
    [Id("claim_jumpers")] readonly Mission claim = new();
    readonly Spawn station = new(), field = new(), barge = new(), raiders = new();
    readonly Step mine = new();

    public override void Define()
    {
        station.Is(Spawns.Existing(Game.Tag("trade_station")));
        // Only asteroid fields: vanilla ship graveyards carry the field tag too.
        field.Is(Spawns.Field(Game.Tag("asteroid_field_poi"), Game.Doodad("cosmoteer.poi_asteroid_field")));
        barge.Is(Spawns.Miner(field, MinerStart.FieldEdge(t => t.Mechanics.ClaimJumpers.EdgeGap)));
        raiders.Is(Spawns.Wave(t => Waves(t.Mechanics.ClaimJumpers)) with
        {
            Tags = [Game.Tag("hc_claim_raider")],
            Wants = new(barge, t => t.Mechanics.ClaimJumpers.TargetFocus),
        });

        var step = Steps.Mine(barge, field, t => t.Mechanics.ClaimJumpers.OreGoal, MineGuard.Near(t => t.Mechanics.ClaimJumpers.GuardRadius)) with
        {
            CollectRadius = t => t.Mechanics.ClaimJumpers.CollectRadius,
            WorkSeconds = t => t.Mechanics.ClaimJumpers.StepSeconds,
            Clear = raiders,
            DrySendsWaves = true,
            LeaveEarly = true,
            Waits = $"{Token.Ship(barge)} waits for a guard: no ship of yours near",
            Clearing = $"{Token.Ship(barge)} has its ore. Drive off the raiders: {Token.Alive(raiders)} left",
        };
        // One wave row for each share of the goal. Limit: the row count comes from the default shares, so a tunables file with more shares
        // adds no wave (one with fewer fails loudly). Revisit if the share count becomes a setting.
        StepDef rows = step.Line($"Guard {Token.Ship(barge)}: {Token.Ore(field)} {Token.Mined(mine)}/{Token.Goal(mine)}");
        for (int i = 0; i < new ClaimJumpersTunables().WaveShares.Length; i++)
        {
            int wave = i;
            rows = rows.AtShare(t => t.Mechanics.ClaimJumpers.WaveShares[wave], Outcomes.Spawn(raiders));
        }
        // The barge waits for a guard, so the time limit stops an accepted job from lasting forever.
        mine.Is(rows.TimeLimit(20 * 60));

        claim.Is(new()
        {
            Offer = Offers.Board(Board.Stations, at: Station.Trade, chance: t => t.Mechanics.MiningGuardChance),
            Title = "Claim Jumpers",
            Text = $"Guard the ore barge <b>{Token.Ship(barge)}</b> while it mines {Token.Ore(field)} at its claim. It works only while a ship of yours is near.\nRaiders come in {Token.Waves(mine)} waves and go for the barge: kill them first. The pay follows the ore in its hold.",
            Faction = Faction.OfferStation,
            // Rival of Sun Mining: two mining outfits, one claim.
            Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 1, RivalGroup = "ore_claims", InformantChance = 0.05f },
            Spawns = [station, field, barge],
            Steps = [mine, Steps.CollectPay],
            // Raiders from C# waves pay no kill fame: 2x money like a vanilla asteroid field clear, and 3x fame (its 2x plus the kill fame).
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(3), Pay.StandardReputation(2)],
        });
    }

    static Wave Waves(ClaimJumpersTunables c) =>
        new(c.ShipsBase, c.ShipsPerTier, c.MaxLiveShips, c.ShipTierBase, c.ShipTierPerTier, c.ShipTierMax, Game.ShipTags(c.ShipTags), c.SpawnDistanceMin, c.SpawnDistanceMax);
}
