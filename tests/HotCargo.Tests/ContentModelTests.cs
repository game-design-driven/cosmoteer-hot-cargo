using HotCargo.Content;
using Xunit;

namespace HotCargo.Tests;

public class ContentModelTests
{
    static StepFact Step(string id, bool hidden = false, bool pay = false, string[]? reads = null, string[]? spawns = null, string[]? starts = null, int line = 10) =>
        new(id, hidden, pay, reads ?? [], spawns ?? [], starts ?? [], line);

    static MissionFact Mission(StepFact[] steps, string[]? offer = null, bool pays = false, string title = "Job") =>
        new("m", title, 100, offer ?? ["site"], steps, pays, [], []);

    static readonly HandleFact[] Handles = [new("mod/m", "mission", 1, false)];

    static List<CheckProblem> Errors(params MissionFact[] missions) =>
        [.. ContentCheckModel.Check(Handles, missions, []).Where(p => p.Severity == CheckSeverity.Error)];

    [Fact]
    public void A_mission_like_the_stash_passes()
    {
        // Reach the site; an outcome spawns the ambush and starts the hidden step that defeats it; the pay waits at a station.
        var stash = Mission(
        [
            Step("find", reads: ["site"], spawns: ["ambush"], starts: ["survive"]),
            Step("survive", hidden: true, reads: ["ambush"]),
            Step("collect", pay: true),
        ], pays: true);
        Assert.Empty(ContentCheckModel.Check(Handles, [stash], []));
    }

    [Fact]
    public void A_step_may_not_read_a_spawn_before_the_mission_spawns_it()
    {
        var early = Mission([Step("fight", reads: ["ambush"]), Step("find", reads: ["site"], spawns: ["ambush"])]);
        Assert.Contains(Errors(early), p => p.Message.Contains("ambush") && p.Message.Contains("before the step"));
    }

    [Fact]
    public void A_hidden_step_needs_an_outcome_that_starts_it_and_a_started_step_must_be_hidden()
    {
        Assert.Contains(Errors(Mission([Step("go", reads: ["site"]), Step("never", hidden: true)])), p => p.Message.Contains("no earlier step of its branch starts it"));
        Assert.Contains(Errors(Mission([Step("go", reads: ["site"], starts: ["next"]), Step("next")])), p => p.Message.Contains("not hidden"));
    }

    [Fact]
    public void A_branch_starts_only_its_own_steps_and_End_needs_a_mission_of_one_branch()
    {
        var watch = Step("watch", reads: ["site"], starts: ["survive"]) with { Track = 0, Ends = true };
        var survive = Step("survive", hidden: true) with { Track = 1 };
        var kill = Step("kill", reads: ["site"]) with { Track = -1 };
        var problems = Errors(Mission([kill, watch, survive]));
        Assert.Contains(problems, p => p.Message.Contains("another branch starts it"));
        Assert.Contains(problems, p => p.Message.Contains("End ends one objective"));
        Assert.Empty(Errors(Mission([kill, watch with { Ends = false }, survive with { Track = 0 }])));
    }

    [Fact]
    public void A_hidden_step_starts_only_from_an_earlier_step()
    {
        var late = Step("late", reads: ["site"], starts: ["early"]);
        Assert.Contains(Errors(Mission([Step("early", hidden: true), late])), p => p.Message.Contains("no earlier step"));
    }

    [Fact]
    public void A_vanilla_defeat_has_no_content_line_and_the_risk_roll_is_a_roll_of_the_mission()
    {
        Assert.Contains(Errors(Mission([Step("kill", reads: ["site"]) with { Track = -1, VanillaOptions = ["Line"] }])), p => p.Message.Contains("cannot run Line"));
        Assert.Contains(Errors(Mission([Step("go", reads: ["site"])]) with { Risk = ("other.trap", false) }), p => p.Message.Contains("not a roll of this mission"));
    }

    [Fact]
    public void Pay_waits_at_a_station_only_with_collect_pay_last_and_else_pays_at_the_site()
    {
        Assert.Empty(Errors(Mission([Step("go", reads: ["site"])], pays: true)));
        Assert.Contains(Errors(Mission([Step("collect", pay: true), Step("go", reads: ["site"])])), p => p.Message.Contains("must be the last step"));
    }

    [Fact]
    public void Handles_need_one_definition_and_a_field()
    {
        var problems = ContentCheckModel.Check([new("mod/a", "spawn", 0, false), new("mod/b", "roll", 2, false), new("mod/c", "step", 0, true)], [], ["mod/m: a spawn"]);
        Assert.Contains(problems, p => p.Where == "mod/a" && p.Message.Contains("no definition"));
        Assert.Contains(problems, p => p.Where == "mod/b" && p.Message.Contains("2 times"));
        Assert.DoesNotContain(problems, p => p.Where == "mod/c");
        Assert.Contains(problems, p => p.Message.Contains("field of a story"));
    }

    [Fact]
    public void Chances_and_weights_at_the_defaults_must_be_valid()
    {
        var bad = new MissionFact("m", "Job", 10, ["site"], [Step("go", reads: ["site"])], false, [("r", 1.5f)], [("r", -1f)]);
        var problems = Errors(bad);
        Assert.Contains(problems, p => p.Message.Contains("0 to 1"));
        Assert.Contains(problems, p => p.Message.Contains("negative"));
    }

    [Fact]
    public void Long_texts_are_warnings_not_errors()
    {
        var problems = ContentCheckModel.Check(Handles, [Mission([Step("go", reads: ["site"], line: 90)], title: new string('x', 41))], []);
        Assert.All(problems, p => Assert.Equal(CheckSeverity.Warning, p.Severity));
        Assert.Equal(2, problems.Count);
    }

    [Fact]
    public void A_growing_chance_starts_at_its_base_grows_per_minute_and_stops_at_its_max()
    {
        Assert.Equal(0.1f, ContentRuntimeModel.Growing(0, 0.1f, 0.04f, 0.9f), 4);
        Assert.Equal(0.34f, ContentRuntimeModel.Growing(360, 0.1f, 0.04f, 0.9f), 4);
        Assert.Equal(0.9f, ContentRuntimeModel.Growing(36000, 0.1f, 0.04f, 0.9f), 4);
        Assert.Equal(0.1f, ContentRuntimeModel.Growing(-60, 0.1f, 0.04f, 0.9f), 4);
        Assert.Equal(34, ContentRuntimeModel.Percent(0.341f));
    }

    [Fact]
    public void Pick_follows_the_weights_and_skips_zero_weights()
    {
        Assert.Equal(0, ContentRuntimeModel.Pick([1f, 1f], 0.49f));
        Assert.Equal(1, ContentRuntimeModel.Pick([1f, 1f], 0.51f));
        Assert.Equal(1, ContentRuntimeModel.Pick([0f, 2f], 0f));
        Assert.Equal(2, ContentRuntimeModel.Pick([1f, -5f, 3f], 0.99f));
        Assert.Equal(-1, ContentRuntimeModel.Pick([0f, 0f], 0.5f));
        Assert.Equal(-1, ContentRuntimeModel.Pick([], 0.5f));
    }

    [Fact]
    public void Ids_and_hashes_are_stable()
    {
        Assert.Equal(ContentRuntimeModel.StableHash("rumoured_stash"), ContentRuntimeModel.StableHash("rumoured_stash"));
        Assert.NotEqual(ContentRuntimeModel.StableHash("a"), ContentRuntimeModel.StableHash("b"));
        Assert.Equal("hc_c_rumoured_stash", ContentRuntimeModel.MetatypeId("yarden_zamir.hot_cargo", "rumoured_stash", own: true));
        Assert.Equal("hc_c_ann_mod_x_y", ContentRuntimeModel.MetatypeId("ann.mod", "x.y", own: false));
    }
}
