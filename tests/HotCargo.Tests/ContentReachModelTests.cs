using HotCargo.Content;
using Xunit;

namespace HotCargo.Tests;

/// <summary>Spec 2661: content that a run of three sectors can never reach. Sector 3 is the Buyer's.</summary>
public class ContentReachModelTests
{
    static readonly SectorGate Free = new();

    static ReachItem Page(string name, SectorGate gate, params string[] sets) => new(name, [new(null, gate)], sets);

    static List<(string Name, string Why)> Lost(params ReachItem[] items) => ContentReachModel.Unreachable(items, 3);

    static SectorGate Aged(string flag, int age) => new() { Flags = [(flag, age)] };

    [Fact]
    public void A_sector_gate_must_open_before_the_run_ends()
    {
        Assert.Empty(Lost(Page("last", new() { MinSector = 3 })));
        Assert.Contains("MinSector 4", Assert.Single(Lost(Page("behind", new() { MinSector = 4 }))).Why);
    }

    [Fact]
    public void Sectors_left_count_back_from_the_last_sector()
    {
        Assert.Empty(Lost(Page("before the Buyer", new() { MinSectorsLeft = 1, MaxSectorsLeft = 1 })));
        Assert.Contains("MinSectorsLeft 3", Assert.Single(Lost(Page("early", new() { MinSectorsLeft = 3 }))).Why);
        // Each limit alone fits, both together do not: sector 3 has no sector left.
        Assert.Contains("MaxSectorsLeft 0", Assert.Single(Lost(Page("both", new() { MaxSector = 2, MaxSectorsLeft = 0 }))).Why);
    }

    [Fact]
    public void A_flag_age_counts_from_the_first_sector_that_can_set_the_flag()
    {
        // The Magpies Return: paid from sector 2 on, and two sectors later there is no sector.
        var paid = Page("rook", new() { MinSector = 2 }, "paid");
        Assert.Empty(Lost(paid, Page("back", Aged("paid", 1))));
        var lost = Assert.Single(Lost(paid, Page("back", Aged("paid", 2))));
        Assert.Equal("back", lost.Name);
        Assert.Contains("sector 2 at the earliest", lost.Why);
        // Set one sector earlier, it fits. The order of the items does not matter.
        Assert.Empty(Lost(Page("back", Aged("paid", 2)), Page("rook", Free, "paid")));
    }

    [Fact]
    public void A_flag_that_nothing_in_reach_sets_never_comes()
    {
        Assert.Contains("nothing in reach sets", Assert.Single(Lost(Page("page", Aged("codes", 0)))).Why);
        Assert.Equal(2, Lost(Page("page", Aged("codes", 0)), Page("setter", new() { MinSector = 4 }, "codes")).Count);
    }

    [Fact]
    public void A_chain_stage_needs_the_sectors_that_it_waits()
    {
        static ReachItem Stage(string name, string from, int after) => new(name, [new(from, new(), after, Later: true)], []);
        ReachItem[] chain = [Page("chain", new() { MinSector = 2 }), Stage("first", "chain", 0), Stage("later", "first", 1), Stage("same system", "later", 0)];
        Assert.Empty(Lost(chain));
        var lost = Lost([.. chain, Stage("too late", "same system", 1), Stage("after that", "too late", 0)]);
        Assert.Equal(["too late", "after that"], lost.Select(l => l.Name));
        Assert.Contains("1 sectors after same system, which starts in sector 3", lost[0].Why);
        Assert.Equal("too late is out of reach", lost[1].Why);
    }

    [Fact]
    public void One_way_in_reach_is_enough_and_no_way_is_none()
    {
        var follow = new ReachItem("follow", [new("dead", Free), new("live", Free)], []);
        Assert.Equal(["dead"], Lost(Page("live", Free), Page("dead", new() { MinSector = 4 }), follow).Select(l => l.Name));
        Assert.Equal(("alone", "nothing opens it"), Assert.Single(Lost(new ReachItem("alone", [], []))));
        // A loop with no start does not reach itself.
        Assert.Equal(2, Lost(new ReachItem("a", [new("b", Free)], []), new ReachItem("b", [new("a", Free)], [])).Count);
    }
}
