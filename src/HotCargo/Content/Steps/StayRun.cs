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
    /// <summary>Spec 141: the players left early; the pay is settled, and the step completes in its next tick.</summary>
    [Serialize(Optional = true)] public bool LeftEarly;
    /// <summary>With Holds: where the ship of the place holds, its place at the step start.</summary>
    [Serialize(Optional = true)] public Vector2? HoldAt;

    /// <summary>The clock is full, but the ship has no room for the item. UI only, not saved.</summary>
    bool _noRoom;
    /// <summary>A ship held an object in the last tick. Tests only, not saved.</summary>
    bool _inside;

    internal override void Start(StepContext c)
    {
        // The objects of the place show on the map once the players take the job.
        var place = c.Mission.SpawnOf(Def(c).Place);
        foreach (var id in place.Markers.Concat(place.World))
            if (c.Sim.Doodads[id] is POIDoodad poi) poi.IsUndiscovered = false;
        if (Def(c).Holds)
        {
            if (Def(c).Place.Definition is not ShipsSpawn) throw new InvalidOperationException($"{c.Step.Name}: only a ship place holds");
            HoldAt = place.Ships.FirstOrDefault()?.DetLocation() ?? place.Location;
            Log.Info($"content stay {c.Step.Name}: the ship holds at {HoldAt}");
        }
    }

    /// <summary>The objects of the place: the live hulls of a ship place (they move), else the points of the place.</summary>
    IReadOnlyList<Circle> Points(StepContext c)
    {
        var place = c.Mission.SpawnOf(Def(c).Place);
        if (Def(c).Place.Definition is not ShipsSpawn) return [.. place.Places.Select(p => new Circle(p, 0f))];
        return [.. place.Ships.Select(a => c.Sim.Ships[a.ShipID]?.DetWorldBoundingCircle ?? new Circle(a.DetLocation() ?? place.Location, 0f))];
    }

    /// <summary>The index of the first object whose clock is not full, or -1.</summary>
    int Current(StepContext c, float need)
    {
        var points = Points(c);
        for (int i = 0; i < points.Count; i++) if (HeldAt(i) < need) return i;
        return -1;
    }

    float HeldAt(int i) => i < Held.Count ? Held[i] : 0f;

    /// <summary>Spec 2635: the clock of the Every rows is the held time of all objects.</summary>
    internal override double? Clock(StepContext c) => Held.Sum();

    /// <summary>C8: the rows fire at the object that the players hold now (the first whose clock is not full; the last one at the end).</summary>
    internal override EffectPlace TriggerPlace(StepContext c) =>
        new((Current(c, Def(c).Seconds(c.T)) is >= 0 and var i ? Points(c)[i] : Points(c)[^1]).Center);

    internal override Vector2? Tick(StepContext c)
    {
        var d = Def(c);
        var t = c.T;
        if (d.Gone(c.Mission, c.Game) is { } why)
        {
            Log.Info($"content stay {c.Step.Name}: {why}");
            c.Mission.Fail(c.Game, why, null, targetLost: true);
            return null;
        }
        var points = Points(c);
        if (LeftEarly) return points[^1].Center;
        // A slack of 1: the ship flies back to its spot when a hit pushes it off.
        if (HoldAt is { } hold && c.Mission.SpawnOf(d.Place).Ships.FirstOrDefault()?.TargetShip is { } holder) Escorts.MoveOrder.To(holder, hold, 1f);
        while (Held.Count < points.Count) Held.Add(0f);
        float need = d.Seconds(t), radius = d.Radius(t);
        bool inside = false;
        for (int i = 0; i < points.Count; i++)
        {
            if (Held[i] >= need || Holder(c, d, points[i], radius) is null) continue;
            inside = true;
            Held[i] = Math.Min(need, Held[i] + c.Dt);
            if (Held[i] >= need) Log.Info($"content stay {c.Step.Name}: object {i + 1} of {points.Count} held");
        }
        _inside = inside;
        var (empty, started, outcome) = StayModel.Step(EmptySeconds, Started, inside, Held.All(h => h >= need), c.Dt, d.LostSeconds?.Invoke(t));
        EmptySeconds = empty;
        Started = started;
        if (outcome == StayOutcome.Lost)
        {
            Log.Info($"content stay {c.Step.Name}: the place is lost after {Held.Sum():0.0} s held");
            c.Mission.Fail(c.Game, "lost", d.LostText, targetLost: false);
            return null;
        }
        if (outcome != StayOutcome.Done) return null;
        if (d.Gives is not { } item) return points[^1].Center;
        // The ship that stays gets the item; with no room the step waits (spec 1144).
        if (Holder(c, d, points[^1], radius) is not { } ship) return null;
        bool room = ship.Resources.AddResources(new ID<ResourceRules>(item.Value), 1, excludeConstructionSinks: true) == 1;
        if (room == _noRoom) { _noRoom = !room; c.Track.Changed(); }
        if (!room) return null;
        Log.Info($"content stay {c.Step.Name}: {ship.Name} gets {item.Value}");
        return ship.DetWorldCenter;
    }

    /// <summary>The first human ship by ID within the radius of the point that has the part it needs.</summary>
    static Ship? Holder(StepContext c, StayStep d, Circle point, float radius) =>
        c.Sim.Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).FirstOrDefault(s => In(s, d.Measure, point, radius) && Fits(s, d.Needs));

    static bool In(Ship s, HotCargo.Content.Measure measure, Circle point, float radius)
    {
        float d = s.DetWorldCenter.DistanceTo(point.Center);
        return measure switch
        {
            HotCargo.Content.Measure.Center => d,
            HotCargo.Content.Measure.Hull => Math.Max(0f, d - s.DetWorldBoundingCircle.Radius),
            HotCargo.Content.Measure.ToHull => Math.Max(0f, d - point.Radius),
            _ => throw new ArgumentOutOfRangeException(nameof(measure), measure, null),
        } <= radius;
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
        if (d.LeaveEarly is not null && Missions.Mechanics.LeaveEarly.Line(c.Track, c.Game) is { } leave) lines.Add(leave);
    }

    internal override string? Fill(StepContext c, Token token)
    {
        var d = Def(c);
        float need = d.Seconds(c.T);
        int i = Current(c, need);
        float held = i < 0 ? need : HeldAt(i);
        return token.Key switch
        {
            TokenKey.Held => Whole(held),
            TokenKey.Need => Whole(need),
            TokenKey.NeedMinutes => Whole(MathF.Round(need / 60f)),
            TokenKey.HeldPercent => Whole(100f * held / need),
            TokenKey.Left => Clock(need - held),
            TokenKey.Done => string.Create(CultureInfo.InvariantCulture, $"{Held.Count(h => h >= need)}/{Points(c).Count}"),
            TokenKey.EmptyLeft => Clock((d.LostSeconds ?? throw new InvalidOperationException($"{c.Step.Name}: empty_left needs a Stay with LostSeconds"))(c.T) - EmptySeconds),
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
            "no_room" => _noRoom ? 1 : 0,
            "inside" => _inside ? 1 : 0,
            "earned" => Earned(c),
            "left_early" => LeftEarly ? 1 : 0,
            _ => null,
        };
    }

    internal override Circle? Area(StepContext c)
    {
        var d = Def(c);
        int i = Current(c, d.Seconds(c.T));
        return i < 0 ? null : new Circle(Points(c)[i].Center, d.Radius(c.T) + (d.Measure == HotCargo.Content.Measure.ToHull ? Points(c)[i].Radius : 0f));
    }

    internal override Missions.FocusTarget? Focus(StepContext c)
    {
        var d = Def(c);
        var place = c.Mission.SpawnOf(d.Place);
        int i = Math.Max(0, Current(c, d.Seconds(c.T)));
        if (d.Place.Definition is ShipsSpawn) return new(c.Mission.NodeId, c.Sim.Ships[place.Ships[i].ShipID], null, place.Ships[i].DetLocation());
        return new(c.Mission.NodeId, null, i < place.Markers.Count ? place.Markers[i] : null, c.Here ? place.Places[i] : null);
    }

    /// <summary>Spec 2677: a place with a loss rule, or a ship that the players hold out at.</summary>
    internal override bool Guards(StepContext c) => Def(c).LostSeconds is not null || Def(c).Place.Definition is ShipsSpawn;

    /// <summary>Spec 141: one share for each whole interval held, of all the intervals of the step; 0 without the option or after the leave.</summary>
    internal override float Earned(StepContext c)
    {
        var d = Def(c);
        if (d.LeaveEarly is not { } every || LeftEarly) return 0f;
        return Missions.Mechanics.MechanicsModel.EarnedFraction(Held.Sum(), d.Seconds(c.T) * Points(c).Count, every(c.T));
    }

    /// <summary>Spec 141: the confirmed leave (LeaveEarlyInput), on every machine. It settles the pay share; the next tick ends the step.</summary>
    internal override void Leave(StepContext c, int playerIndex)
    {
        float earned = Earned(c);
        if (earned <= 0f || c.Mission.Mission is not { } m)
        {
            Log.Info($"content stay {c.Step.Name}: leave from player {playerIndex} does not apply now");
            return;
        }
        Log.Info($"content stay {c.Step.Name}: player {playerIndex} left early at {Held.Sum():0} s, keeping {earned:0.000} of the pay");
        SettlePay(c, earned);
        LeftEarly = true;
        c.Track.Changed();
    }

    /// <summary>Tests (ms_clock): adds the seconds to the clocks in order, each up to its need.</summary>
    internal override void AddClock(StepContext c, double seconds)
    {
        float need = Def(c).Seconds(c.T);
        var points = Points(c);
        while (Held.Count < points.Count) Held.Add(0f);
        float left = (float)seconds;
        for (int i = 0; i < Held.Count && left > 0f; i++)
        {
            float add = Math.Min(left, need - Held[i]);
            Held[i] += add;
            left -= add;
        }
        Started = true;
    }

    /// <summary>Tests (ms_step): every clock is full, and the first ship stands at the place to take the item.</summary>
    internal override void Finish(StepContext c)
    {
        var d = Def(c);
        var points = Points(c);
        Held = [.. points.Select(_ => d.Seconds(c.T))];
        Started = true;
        var player = SimQueries.NearestHumanShip(c.Sim, points[^1].Center) ?? throw new InvalidOperationException("no human ship");
        // A step that gives an item (Gives) gives it to a ship inside the place, so the ship lands within the step's radius by its measure.
        var point = points[^1];
        float inside = d.Measure switch
        {
            HotCargo.Content.Measure.Center => d.Radius(c.T),
            HotCargo.Content.Measure.Hull => d.Radius(c.T) + player.WorldBoundingRadius,
            HotCargo.Content.Measure.ToHull => d.Radius(c.T) + point.Radius,
            _ => throw new ArgumentOutOfRangeException(nameof(d.Measure), d.Measure, null),
        };
        // The place can lie in a sun's heat (a sundive wreck), so a spot in the heat zone counts.
        SimQueries.Teleport(player, SimQueries.ClearSpotNear(c.Sim, point.Center, Math.Min(100f + point.Radius, inside / 2f), player.WorldBoundingRadius, inHeat: true));
    }
}
