using HotCargo.Settle;
using Xunit;

namespace HotCargo.Tests;

public class SettleModelTests
{
    [Fact]
    public void Behind_needs_every_system_behind_and_at_least_one()
    {
        Assert.True(SettleModel.Behind([1, 2], 3));
        Assert.False(SettleModel.Behind([1, 3], 3));
        Assert.False(SettleModel.Behind([], 3));
        Assert.False(SettleModel.Behind([1, null], 3));
    }

    [Fact]
    public void Kind_needs_a_client_and_prefers_unpaid_then_guard()
    {
        Assert.Equal(LeftKind.None, SettleModel.Kind(hasFaction: false, onlyPayLeft: true, guards: true));
        Assert.Equal(LeftKind.Unpaid, SettleModel.Kind(hasFaction: true, onlyPayLeft: true, guards: true));
        Assert.Equal(LeftKind.Guard, SettleModel.Kind(hasFaction: true, onlyPayLeft: false, guards: true));
        Assert.Equal(LeftKind.Job, SettleModel.Kind(hasFaction: true, onlyPayLeft: false, guards: false));
    }

    [Fact]
    public void Chance_and_share_stay_in_their_ranges_and_rise_with_standing()
    {
        float Chance(float rep, float heat) => SettleModel.Lerp(0.65f, 0.85f, SettleModel.Score(rep, heat, 0.25f));
        Assert.Equal(0.75f, Chance(0f, 0f), 5);
        Assert.Equal(0.85f, Chance(1f, 0f), 5);
        Assert.Equal(0.65f, Chance(-1f, 100f), 5);
        Assert.Equal(0.70f, Chance(0f, 100f), 5);
        Assert.Equal(0.85f, Chance(5f, -20f), 5);
        Assert.True(Chance(0.5f, 40f) > Chance(0f, 40f));
        Assert.Equal(0.8f, SettleModel.Lerp(0.5f, 0.8f, SettleModel.Score(1f, 0f, 0.25f)), 5);
    }

    [Fact]
    public void Pay_rounds_and_never_goes_below_zero()
    {
        Assert.Equal(9500, SettleModel.Pay(12000, 0.8f, 500));
        Assert.Equal(0, SettleModel.Pay(12000, -1f, 500));
        Assert.Equal(0, SettleModel.Pay(0, 0.8f, 500));
        Assert.Throws<ArgumentOutOfRangeException>(() => SettleModel.Pay(1000, 0.5f, 0));
    }
}
