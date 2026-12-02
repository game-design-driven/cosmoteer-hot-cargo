using HotCargo.Factions;
using Xunit;

namespace HotCargo.Tests;

public class JumpModelTests
{
    [Fact]
    public void Unblocked_charge_fixes_kind_and_switch_consumes_it()
    {
        var state = new JumpState();
        Assert.Equal(JumpKind.View, state.PendingKind);

        var res = state.OnCharge(isGameSavingBlocked: false, () => JumpKind.RelayClear);
        Assert.Equal(JumpChargeResult.Start, res);
        Assert.Equal(JumpKind.RelayClear, state.Charged);
        Assert.False(state.Waiting);
        Assert.Equal(1, state.JumpStarts);

        // Even if hunters arrive before JumpToNode runs after the barrier, the charged kind wins (spec 650).
        var kind = state.OnSwitch(doFtlAnimation: true, () => JumpKind.RelayWatched);
        Assert.Equal(JumpKind.RelayClear, kind);
        Assert.Equal(JumpKind.RelayClear, state.PendingKind);
        Assert.Null(state.Charged);
    }

    [Fact]
    public void Save_blocked_charge_waits_for_tick_and_fixes_kind_when_block_clears()
    {
        var state = new JumpState();
        bool kindEvaluated = false;

        Assert.Equal(JumpChargeResult.WaitStarted, state.OnCharge(isGameSavingBlocked: true, () => { kindEvaluated = true; return JumpKind.RelayClear; }));
        Assert.True(state.Waiting);
        Assert.False(kindEvaluated);
        Assert.Equal(0, state.JumpStarts);
        Assert.Null(state.Charged);

        // Duplicate charge while already waiting does not restart the wait.
        Assert.Equal(JumpChargeResult.AlreadyWaiting, state.OnCharge(isGameSavingBlocked: true, () => JumpKind.RelayClear));
        Assert.Equal(0, state.JumpStarts);

        // While the save block holds, ticks keep waiting.
        Assert.False(state.Tick(hasDestination: true, isDoingNodeJump: false, isGameSavingBlocked: true));
        Assert.True(state.Waiting);

        // On the first sim tick after the block clears, Tick signals to start the jump once.
        Assert.True(state.Tick(hasDestination: true, isDoingNodeJump: false, isGameSavingBlocked: false));
        Assert.False(state.Waiting);
        Assert.False(state.Tick(hasDestination: true, isDoingNodeJump: false, isGameSavingBlocked: false));

        // The re-entered DoHumanPlayersFtlJump now fixes the kind from current sim state.
        Assert.Equal(JumpChargeResult.Start, state.OnCharge(isGameSavingBlocked: false, () => JumpKind.RelayWatched));
        Assert.Equal(JumpKind.RelayWatched, state.Charged);
        Assert.Equal(1, state.JumpStarts);
    }

    [Fact]
    public void Tick_cancels_wait_when_destination_clears_or_jump_already_started()
    {
        var state = new JumpState();
        state.OnCharge(isGameSavingBlocked: true, () => JumpKind.RelayClear);
        Assert.False(state.Tick(hasDestination: false, isDoingNodeJump: false, isGameSavingBlocked: false));
        Assert.False(state.Waiting);

        state.OnCharge(isGameSavingBlocked: true, () => JumpKind.RelayClear);
        Assert.False(state.Tick(hasDestination: true, isDoingNodeJump: true, isGameSavingBlocked: false));
        Assert.False(state.Waiting);
    }

    [Fact]
    public void Switch_uses_test_override_once_and_view_without_animation()
    {
        var state = new JumpState { TestOverride = JumpKind.RelayWatched };

        Assert.Equal(JumpKind.RelayWatched, state.OnSwitch(doFtlAnimation: false, () => JumpKind.RelayClear));
        Assert.Null(state.TestOverride);
        Assert.Equal(JumpKind.RelayWatched, state.PendingKind);

        Assert.Equal(JumpKind.View, state.OnSwitch(doFtlAnimation: false, () => JumpKind.RelayClear));
        Assert.Equal(JumpKind.View, state.PendingKind);
    }

    [Fact]
    public void Switch_and_reset_clear_all_transient_state_across_runs()
    {
        var state = new JumpState();
        state.OnCharge(isGameSavingBlocked: false, () => JumpKind.RelayClear);
        state.OnCharge(isGameSavingBlocked: true, () => JumpKind.RelayClear);
        state.TestOverride = JumpKind.RelayWatched;
        Assert.True(state.Waiting);
        Assert.Equal(1, state.JumpStarts);

        // Reset (on GameStarted) clears everything, including JumpStarts and PendingKind.
        state.OnSwitch(doFtlAnimation: true, () => JumpKind.RelayClear);
        Assert.False(state.Waiting);
        Assert.Equal(JumpKind.RelayWatched, state.PendingKind);

        state.Reset();
        Assert.Equal(JumpKind.View, state.PendingKind);
        Assert.Null(state.Charged);
        Assert.False(state.Waiting);
        Assert.Null(state.TestOverride);
        Assert.Equal(0, state.JumpStarts);
    }
}
