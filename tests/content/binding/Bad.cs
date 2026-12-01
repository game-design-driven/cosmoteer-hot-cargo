using HotCargo.Content;
[assembly: ContentApi(1, 0)]
// A ship spawn with neither a design nor a ship pick: it compiles and passes the load checks, and only the binding refuses it.
sealed class Bad : Story
{
    readonly Mission job = new();
    readonly Spawn target = new();
    readonly Step kill = new();
    public override void Define()
    {
        target.Is(Spawns.Ships(Allegiance.Unique));
        kill.Is(Steps.Defeat(target));
        job.Is(new() { Offer = Offers.Board(Board.Bounty, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [target], Steps = [kill, Steps.CollectPay] });
    }
}
