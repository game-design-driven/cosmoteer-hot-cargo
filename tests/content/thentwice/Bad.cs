using HotCargo.Content;
[assembly: ContentApi(1, 0)]
// A step that an outcome starts and that the step list holds too: the binding places it after its start, so the list must not.
sealed class Bad : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new(), next = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodads.PoiTargetArea, size: 100, hidden: false));
        next.Is(Steps.Reach(Fleet.Any, site, radius: 100).Line("Next"));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line("Go").OnEnd(Outcomes.Then(next)));
        job.Is(new() { Offer = Offers.Board(Board.Bounty, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go, next] });
    }
}
