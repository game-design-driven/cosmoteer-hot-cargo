using HotCargo.Content;
[assembly: ContentApi(1, 0)]
sealed class Bad : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new(), never = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodads.PoiTargetArea, size: 100, hidden: false));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line("Go"));
        never.Is(Steps.Reach(Fleet.Any, site, radius: 100).Hidden().Line("Never"));
        job.Is(new() { Offer = Offers.Board(Board.Bounty, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go, never] });
    }
}
