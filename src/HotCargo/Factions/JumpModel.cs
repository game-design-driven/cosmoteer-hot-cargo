namespace HotCargo.Factions;

/// <summary>Result of a DoHumanPlayersFtlJump attempt (spec 653).</summary>
public enum JumpChargeResult
{
    /// <summary>No save block: proceed with the vanilla jump now.</summary>
    Start,
    /// <summary>Game saving is blocked: enter the wait state and retry on a sim tick once it clears.</summary>
    WaitStarted,
    /// <summary>Game saving is blocked and a jump is already waiting.</summary>
    AlreadyWaiting,
}

/// <summary>
/// Pure per-run state machine for relay jumps and save-blocked jump waits (spec 650, 653).
/// No game types, so unit tests run without the game.
/// </summary>
public sealed class JumpState
{
    /// <summary>The kind of the system switch currently in flight.</summary>
    public JumpKind PendingKind { get; private set; } = JumpKind.View;

    /// <summary>The kind fixed when DoHumanPlayersFtlJump charges fuel, before JumpToNode runs after a barrier.</summary>
    public JumpKind? Charged { get; private set; }

    /// <summary>True while a jump waits inside Run.Hooks.Tick for the vanilla save block to clear (spec 653).</summary>
    public bool Waiting { get; private set; }

    /// <summary>Tests: the kind of the next JumpToNode call, for jumps without the FTL animation.</summary>
    public JumpKind? TestOverride { get; set; }

    /// <summary>Jumps that started (ran past the save block check) in this run. For tests.</summary>
    public int JumpStarts { get; private set; }

    /// <summary>Resets all per-run transient jump state (new run, load, co-op join, or resync).</summary>
    public void Reset()
    {
        PendingKind = JumpKind.View;
        Charged = null;
        Waiting = false;
        TestOverride = null;
        JumpStarts = 0;
    }

    /// <summary>
    /// Handles a DoHumanPlayersFtlJump attempt. While saving is blocked, defers the jump to the sim tick;
    /// otherwise fixes the jump kind from current sim state and counts the jump start.
    /// </summary>
    public JumpChargeResult OnCharge(bool isGameSavingBlocked, Func<JumpKind> kindNow)
    {
        if (isGameSavingBlocked)
        {
            if (Waiting) return JumpChargeResult.AlreadyWaiting;
            Waiting = true;
            return JumpChargeResult.WaitStarted;
        }
        Waiting = false;
        Charged = kindNow();
        JumpStarts++;
        return JumpChargeResult.Start;
    }

    /// <summary>
    /// Advances a waiting jump inside a deterministic sim tick.
    /// Returns true on the tick when the save block has cleared and the jump should start.
    /// Cancels the wait if the destination was cleared or a jump is already in progress.
    /// </summary>
    public bool Tick(bool hasDestination, bool isDoingNodeJump, bool isGameSavingBlocked)
    {
        if (!Waiting) return false;
        if (!hasDestination || isDoingNodeJump)
        {
            Waiting = false;
            return false;
        }
        if (isGameSavingBlocked) return false;
        Waiting = false;
        return true;
    }

    /// <summary>
    /// Fixes PendingKind at JumpToNode from TestOverride, the charged kind, or current sim state, and clears one-shot fields.
    /// </summary>
    public JumpKind OnSwitch(bool doFtlAnimation, Func<JumpKind> kindNow)
    {
        var kind = TestOverride ?? (doFtlAnimation ? Charged ?? kindNow() : JumpKind.View);
        TestOverride = null;
        Charged = null;
        Waiting = false;
        PendingKind = kind;
        return kind;
    }
}
