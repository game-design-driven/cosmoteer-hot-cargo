using HotCargo.Content;
[assembly: ContentApi(1, 0)]
// Two steps that start each other: a step runs once, so the check refuses the second start instead of placing it forever.
sealed class Bad : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new(), back = new(), again = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodads.PoiTargetArea, size: 100, hidden: false));
        back.Is(Steps.Reach(Fleet.Any, site, radius: 100).Line("Back").OnEnd(Outcomes.Then(again)));
        again.Is(Steps.Reach(Fleet.Any, site, radius: 100).Line("Again").OnEnd(Outcomes.Then(back)));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line("Go").OnEnd(Outcomes.Then(back)));
        job.Is(new() { Offer = Offers.Board(Board.Bounty, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go] });
    }
}
