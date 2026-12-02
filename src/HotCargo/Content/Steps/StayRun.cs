using System.Globalization;
using Cosmoteer.Data;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Parts.Sensors;
using Cosmoteer.Simulation.Doodads;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2632: the runtime of <see cref="StayStep"/> (Survey, Hold the Pass, the Sundive dive). Each object of the place has a clock that
/// runs while a human ship that fits stays within the radius; it adds up over visits. The rules of the clocks are in <see cref="StayModel"/>.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoStay")]
internal sealed class StayRun : StepRun<StayStep>
{
    /// <summary>Held seconds for each object of the place, in spawn order.</summary>
    [Serialize(Optional = true)] public List<float> Held = [];
    [Serialize(Optional = true)] public float EmptySeconds;
    [Serialize(Optional = true)] public bool Started;
    /// <summary>For each Every row, how often it fired.</summary>
    [Serialize(Optional = true)] public List<int> Fired = [];

    /// <summary>The clock is full, but the ship has no room for the item. UI only, not saved.</summary>
    bool _noRoom;

    internal override void Start(StepContext c)
    {
        // The objects of the place show on the map once the players take the job.
        var place = c.Mission.SpawnOf(Def(c).Place);
        foreach (var id in place.Markers.Concat(place.World))
            if (c.Sim.Doodads[id] is POIDoodad poi) poi.IsUndiscovered = false;
    }

    IReadOnlyList<Vector2> Points(StepContext c) => c.Mission.SpawnOf(Def(c).Place).Places;

    /// <summary>The index of the first object whose clock is not full, or -1.</summary>
    int Current(StepContext c, float need)
    {
        var points = Points(c);
        for (int i = 0; i < points.Count; i++) if (HeldAt(i) < need) return i;
        return -1;
    }

    float HeldAt(int i) => i < Held.Count ? Held[i] : 0f;

    internal override Vector2? Tick(StepContext c)
    {
        var d = Def(c);
        var t = c.T;
        var points = Points(c);
        while (Held.Count < points.Count) Held.Add(0f);
        while (Fired.Count < d.EveryRows.Count) Fired.Add(0);
        float need = d.Seconds(t), radius = d.Radius(t);
        float before = Held.Sum();
        bool inside = false;
        for (int i = 0; i < points.Count; i++)
        {
            if (Held[i] >= need || Holder(c, d, points[i], radius) is null) continue;
            inside = true;
            Held[i] = Math.Min(need, Held[i] + c.Dt);
            if (Held[i] >= need) Log.Info($"content stay {c.Step.Name}: object {i + 1} of {points.Count} held");
        }
        var (empty, started, outcome) = StayModel.Step(EmptySeconds, Started, inside, Held.All(h => h >= need), c.Dt, d.LostSeconds?.Invoke(t));
        EmptySeconds = empty;
        Started = started;
        if (outcome == StayOutcome.Lost)
        {
            Log.Info($"content stay {c.Step.Name}: the place is lost after {Held.Sum():0.0} s held");
            c.Mission.Fail(c.Game, "lost", d.LostText);
            return null;
        }
        if (outcome == StayOutcome.Holding)
        {
            // A wave comes at the object that the players hold now (the first whose clock is not full; the last one at the end).
            var at = Current(c, need) is >= 0 and var i ? points[i] : points[^1];
            for (int row = 0; row < d.EveryRows.Count; row++)
                for (int n = StayModel.Due(before, Held.Sum(), d.EveryRows[row].Seconds(t)); n > 0; n--)
                {
                    Fired[row]++;
                    c.Mission.RunEffects(c.Sim, d.EveryRows[row].Effects, at);
                }
        }
        if (outcome != StayOutcome.Done) return null;
        if (d.Gives is not { } item) return points[^1];
        // The ship that stays gets the item; with no room the step waits (spec 1144).
        if (Holder(c, d, points[^1], radius) is not { } ship) return null;
        bool room = ship.Resources.AddResources(new ID<ResourceRules>(item.Value), 1, excludeConstructionSinks: true) == 1;
        if (room == _noRoom) { _noRoom = !room; c.Track.Changed(); }
        if (!room) return null;
        Log.Info($"content stay {c.Step.Name}: {ship.Name} gets {item.Value}");
        return ship.DetWorldCenter;
    }

    /// <summary>The first human ship by ID within the radius of the point that has the part it needs.</summary>
    static Ship? Holder(StepContext c, StayStep d, Vector2 point, float radius) =>
        c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).FirstOrDefault(s => In(s, d.Measure, point, radius) && Fits(s, d.Needs));

    static bool In(Ship s, HotCargo.Content.Measure measure, Vector2 point, float radius)
    {
        float d = s.DetWorldCenter.DistanceTo(point);
        return (measure == HotCargo.Content.Measure.Hull ? Math.Max(0f, d - s.DetWorldBoundingCircle.Radius) : d) <= radius;
    }

    static bool Fits(Ship s, Works need) => need switch
    {
        Works.Any => true,
        // Any part with a Sensor component that works now: crewed, powered, not damaged off.
        Works.Sensor => s.Parts.Any(p => p.Components.Any(x => x is Sensor { IsOperational: true })),
        _ => throw new ArgumentOutOfRangeException(nameof(need), need, null),
    };

    internal override void Lines(StepContext c, List<Objective.DisplayLine> lines)
    {
        var d = Def(c);
        float need = d.Seconds(c.T);
        c.Mission.AddLine(c, lines, !Started && d.Before is not null ? d.Before : d.LineText, CompletionState.InProgress);
        if (d.Progress is not null && Current(c, need) is >= 0 and var i && HeldAt(i) > 0f) c.Mission.AddLine(c, lines, d.Progress, CompletionState.InProgress);
        if (d.Empty is not null && Started && EmptySeconds > 0f) c.Mission.AddLine(c, lines, d.Empty, CompletionState.InProgress);
        if (d.NoRoom is not null && _noRoom) c.Mission.AddLine(c, lines, d.NoRoom, CompletionState.InProgress);
    }

    internal override string? Fill(StepContext c, Token token)
    {
        var d = Def(c);
        float need = d.Seconds(c.T);
        int i = Current(c, need);
        float held = i < 0 ? need : HeldAt(i);
        return token.Key switch
        {
            "held" => Whole(held),
            "need" => Whole(need),
            "held_percent" => Whole(100f * held / need),
            "left" => Clock(need - held),
            "done" => string.Create(CultureInfo.InvariantCulture, $"{Held.Count(h => h >= need)}/{Points(c).Count}"),
            "empty_left" => Clock((d.LostSeconds?.Invoke(c.T) ?? 0f) - EmptySeconds),
            _ => null,
        };
    }

    internal override double? Measure(StepContext c, string name)
    {
        float need = Def(c).Seconds(c.T);
        int i = Current(c, need);
        return name switch
        {
            "held" => i < 0 ? need : HeldAt(i),
            "held_total" => Held.Sum(),
            "done" => Held.Count(h => h >= need),
            "places" => Points(c).Count,
            "empty" => EmptySeconds,
            "started" => Started ? 1 : 0,
            "fired" => Fired.Sum(),
            "no_room" => _noRoom ? 1 : 0,
            _ => null,
        };
    }

    internal override int Shown(StepContext c)
    {
        float need = Def(c).Seconds(c.T);
        int i = Current(c, need);
        return HashCode.Combine((int)Math.Ceiling(Held.Sum()), (int)Math.Ceiling(EmptySeconds), Started, _noRoom, i); // determinism: UI only
    }

    internal override Circle? Area(StepContext c)
    {
        var d = Def(c);
        int i = Current(c, d.Seconds(c.T));
        return i < 0 ? null : new Circle(Points(c)[i], d.Radius(c.T));
    }

    internal override Missions.FocusTarget? Focus(StepContext c)
    {
        var d = Def(c);
        var place = c.Mission.SpawnOf(d.Place);
        int i = Math.Max(0, Current(c, d.Seconds(c.T)));
        return new(c.Mission.NodeId, null, i < place.Markers.Count ? place.Markers[i] : null, c.Here ? place.Places[i] : null);
    }

    internal override bool Guards(StepContext c) => Def(c).LostSeconds is not null;

    /// <summary>Tests (ms_step): every clock is full, and the first ship stands at the place to take the item.</summary>
    internal override void Finish(StepContext c)
    {
        var d = Def(c);
        var points = Points(c);
        Held = [.. points.Select(_ => d.Seconds(c.T))];
        Started = true;
        var player = SimQueries.NearestHumanShip(c.Sim, points[^1]) ?? throw new InvalidOperationException("no human ship");
        Dev.Autotest.Teleport(player, Dev.Autotest.ClearSpotNear(c.Sim, points[^1], 100f, player.WorldBoundingRadius));
    }
}
