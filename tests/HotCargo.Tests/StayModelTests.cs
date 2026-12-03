using HotCargo.Content;
using Xunit;

namespace HotCargo.Tests;

public class StayModelTests
{
    [Fact]
    public void A_stay_waits_for_the_first_entry_then_holds_and_is_done()
    {
        var (empty, started, o1) = StayModel.Step(0f, false, inside: false, full: false, 10f, lostSeconds: 5f);
        Assert.Equal(StayOutcome.Waiting, o1); // an empty place before the first entry is never lost
        Assert.False(started);
        var (_, started2, o2) = StayModel.Step(empty, started, inside: true, full: false, 1f, 5f);
        Assert.Equal(StayOutcome.Holding, o2);
        Assert.True(started2);
        Assert.Equal(StayOutcome.Done, StayModel.Step(0f, true, inside: true, full: true, 1f, 5f).Outcome);
    }

    [Fact]
    public void An_empty_place_is_lost_after_its_seconds_and_a_return_resets_the_count()
    {
        var (empty, _, o1) = StayModel.Step(0f, true, inside: false, full: false, 4f, 5f);
        Assert.Equal(StayOutcome.Holding, o1);
        Assert.Equal(4f, empty);
        Assert.Equal(0f, StayModel.Step(empty, true, inside: true, full: false, 0.1f, 5f).Empty);
        Assert.Equal(StayOutcome.Lost, StayModel.Step(empty, true, inside: false, full: false, 1f, 5f).Outcome);
        // Without a loss rule the place waits forever.
        Assert.Equal(StayOutcome.Holding, StayModel.Step(1000f, true, inside: false, full: false, 1f, null).Outcome);
    }

    [Fact]
    public void A_row_fires_once_per_interval_of_the_clock()
    {
        Assert.Equal(0, StayModel.Due(0f, 34.9f, 35f));
        Assert.Equal(1, StayModel.Due(34.9f, 35f, 35f));
        Assert.Equal(2, StayModel.Due(30f, 75f, 35f));
        Assert.Equal(0, StayModel.Due(40f, 40f, 35f));
        Assert.Equal(0, StayModel.Due(0f, 100f, 0f));
    }
}
