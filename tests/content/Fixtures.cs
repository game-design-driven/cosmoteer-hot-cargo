// Spec 2667: bad content for the game test content-check. Each story here has one mistake, and the check must name it. The stories
// compile with the mod in the namespace HotCargo.Content.Fixtures, which the content load skips; content_fixture loads one at a time.
using HotCargo.Events;

namespace HotCargo.Content.Fixtures;

/// <summary>A handle with no definition.</summary>
sealed class Undefined : Story
{
    readonly Spawn site = new();
    public override void Define() { }
}

/// <summary>A step that an outcome starts and that the step list holds too: the binding places it after its start, so the list must not.</summary>
sealed class ThenTwice : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new(), next = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 100, MarkerVisibility.Shown));
        next.Is(Steps.Reach(Fleet.Any, site, radius: 100).Line("Next"));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line("Go").OnEnd(Outcomes.Then(next)));
        job.Is(new() { Offer = Offers.Board(Board.Bounties, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go, next] });
    }
}

/// <summary>Two steps that start each other: a step runs once, so the check refuses the second start instead of placing it forever.</summary>
sealed class ThenCycle : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new(), back = new(), again = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 100, MarkerVisibility.Shown));
        back.Is(Steps.Reach(Fleet.Any, site, radius: 100).Line("Back").OnEnd(Outcomes.Then(again)));
        again.Is(Steps.Reach(Fleet.Any, site, radius: 100).Line("Again").OnEnd(Outcomes.Then(back)));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line("Go").OnEnd(Outcomes.Then(back)));
        job.Is(new() { Offer = Offers.Board(Board.Bounties, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go] });
    }
}

/// <summary>A choice whose outcomes differ in more than their text, with no Gamble marker (pillar 2206).</summary>
sealed class Gamble : Story
{
    readonly Page beacon = new();
    public override void Define() => beacon.Is(new()
    {
        Title = "Beacon",
        Text = "A beacon.",
        Choices =
        [
            new("Answer it.") { Outcomes = [new() { Text = "Pay.", Money = 1f }, new() { Text = "Trap.", Heat = 10f }] },
            new("Leave.") { Outcomes = [new() { Text = "You leave." }] },
        ],
    });
}

/// <summary>An option with a chance that its row does not show (pillar 2206).</summary>
sealed class HiddenChance : Story
{
    readonly Page leak = new();
    public override void Define() => leak.Is(new()
    {
        Title = "Leak",
        Text = "A leak.",
        Options = [new("Send the crew.") { Pay = PayKind.CrewWork, RiskChance = 0.2f, Risk = new() { Text = "Fire.", Crew = -1 } }],
        Choices =
        [
            new("Stop it.") { NeedPoints = 1f, Outcomes = [new() { Text = "It holds." }] },
            new("Leave.") { Outcomes = [new() { Text = "You leave." }] },
        ],
    });
}

/// <summary>A ship spawn with neither a design nor a ship pick: it passes the load checks, and only the binding refuses it.</summary>
sealed class Binding : Story
{
    readonly Mission job = new();
    readonly Spawn target = new();
    readonly Step kill = new();
    public override void Define()
    {
        target.Is(Spawns.Ships(Allegiance.Unique));
        kill.Is(Steps.Defeat(target));
        job.Is(new() { Offer = Offers.Board(Board.Bounties, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [target], Steps = [kill, Steps.CollectPay] });
    }
}

/// <summary>A game ID that the loaded rules do not have (spec 2615).</summary>
sealed class Typo : Story
{
    readonly Spawn site = new();
    public override void Define() => site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_areaa"), size: 100, MarkerVisibility.Shown));
}

/// <summary>A page token in a mission line: only a page fills it (spec 2618).</summary>
sealed class PageTokenInMission : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 100, MarkerVisibility.Shown));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line($"Find {Token.MemShip}"));
        job.Is(new() { Offer = Offers.Board(Board.Bounties, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go] });
    }
}

/// <summary>A mission token on a page: a page has no mission to fill it from (spec 2618).</summary>
sealed class MissionTokenOnPage : Story
{
    readonly Page beacon = new();
    public override void Define() => beacon.Is(new()
    {
        Title = "Beacon",
        Text = $"A beacon in {Token.MissionSystem}.",
        Choices = [new("Leave.") { Outcomes = [new() { Text = "You leave." }] }],
    });
}

/// <summary>A Stay token on a step that is no Stay (spec 2618).</summary>
sealed class TokenSubjectKind : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 100, MarkerVisibility.Shown));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line($"Go ({Token.Left(go)})"));
        job.Is(new() { Offer = Offers.Board(Board.Bounties, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go] });
    }
}

/// <summary>A page outcome that starts a board mission: only a mission with Offers.FromOutcome comes from an outcome (spec 2626).</summary>
sealed class OutcomeStartsBoardMission : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new();
    readonly Page beacon = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 100, MarkerVisibility.Shown));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line("Go"));
        job.Is(new() { Offer = Offers.Board(Board.Bounties, Station.Trade, _ => 1f), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go] });
        beacon.Is(new() { Title = "Beacon", Text = "A beacon.", Choices = [new("Answer.") { Outcomes = [new() { Text = "A job.", Mission = job }] }] });
    }
}

/// <summary>A spawn of an outcome mission that places from its parent: an outcome mission places from the fleet (spec 2624, 2626).</summary>
sealed class OutcomeSpawnNoFleet : Story
{
    readonly Mission job = new();
    readonly Spawn site = new();
    readonly Step go = new();
    public override void Define()
    {
        site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 100, MarkerVisibility.Shown));
        go.Is(Steps.Reach(Fleet.Any, site, radius: 500).Line("Go"));
        job.Is(new() { Offer = Offers.FromOutcome(Board.Encounter), Title = "Job", Text = "Job.", Spawns = [site], Steps = [go] });
    }
}
