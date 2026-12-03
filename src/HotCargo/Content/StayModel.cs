namespace HotCargo.Content;

/// <summary>Spec 2632: what a stay does in one tick.</summary>
public enum StayOutcome { Waiting, Holding, Done, Lost }

/// <summary>Pure rules of <see cref="StayStep"/> (spec 2632, 2635). No game types; the unit tests call them.</summary>
public static class StayModel
{
    /// <summary>
    /// One tick of a stay: a ship inside resets the empty clock and starts the stay; after the start, an empty place counts toward the
    /// loss. With every clock full the stay is done, before any loss.
    /// </summary>
    /// <param name="lostSeconds">Null: the place is never lost.</param>
    public static (float Empty, bool Started, StayOutcome Outcome) Step(float empty, bool started, bool inside, bool full, float dt, float? lostSeconds)
    {
        if (full) return (0f, true, StayOutcome.Done);
        if (inside) return (0f, true, StayOutcome.Holding);
        if (!started) return (empty, false, StayOutcome.Waiting);
        float next = empty + dt;
        return (next, true, lostSeconds is { } lost && next >= lost ? StayOutcome.Lost : StayOutcome.Holding);
    }

    /// <summary>How many multiples of the interval the clock passed from before to after. A wave comes at each one.</summary>
    public static int Due(float before, float after, float interval) =>
        interval <= 0f ? 0 : Math.Max(0, (int)MathF.Floor(after / interval) - (int)MathF.Floor(before / interval));
}
