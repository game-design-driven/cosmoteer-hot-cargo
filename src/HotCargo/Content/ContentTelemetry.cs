using HotCargo.Telemetry;

namespace HotCargo.Content;

/// <summary>
/// Spec 2674: the telemetry of every content mission, with no code in the mission: each step that ends, each roll, each spawn, and the
/// end of each content mission. The fields name content IDs, so a report groups by mission, step and roll.
/// </summary>
internal static class ContentTelemetry
{
    /// <param name="how">"done", or "skipped" (the players left during a Leave.Skip step).</param>
    internal static void Step(ContentObjective o, int track, string step, string how) =>
        Tele.Emit(Cat.Missions, "content.step", (o, track, step, how), static (w, x) =>
        {
            Common(w, x.o);
            w.WriteNumber("track", x.track);
            w.WriteString("step", x.step);
            w.WriteString("how", x.how);
        });

    internal static void Roll(ContentObjective o, string roll, float chance, float draw, bool hit, int outcome) =>
        Tele.Emit(Cat.Missions, "content.roll", (o, roll, chance, draw, hit, outcome), static (w, x) =>
        {
            Common(w, x.o);
            w.WriteString("roll", x.roll);
            Tele.Num(w, "chance", x.chance);
            Tele.Num(w, "draw", x.draw);
            w.WriteBoolean("hit", x.hit);
            w.WriteNumber("outcome", x.outcome);
        });

    internal static void Spawn(ContentObjective o, string spawn, int ships) =>
        Tele.Emit(Cat.Missions, "content.spawn", (o, spawn, ships), static (w, x) =>
        {
            Common(w, x.o);
            w.WriteString("spawn", x.spawn);
            w.WriteNumber("ships", x.ships);
        });

    /// <summary>Spec 2637: a player ran an order of a step.</summary>
    internal static void Order(ContentObjective o, string step, int order, int player) =>
        Tele.Emit(Cat.Missions, "content.order", (o, step, order, player), static (w, x) =>
        {
            Common(w, x.o);
            w.WriteString("step", x.step);
            w.WriteNumber("order", x.order);
            w.WriteNumber("player", x.player);
        });

    /// <param name="result">"completed", "no_pay" (ended without pay) or "failed".</param>
    internal static void End(ContentObjective o, string result, string why) =>
        Tele.Emit(Cat.Missions, "content.end", (o, result, why), static (w, x) =>
        {
            Common(w, x.o);
            w.WriteString("result", x.result);
            if (x.why.Length > 0) w.WriteString("why", x.why);
            w.WriteNumber("paid", x.o.PayFired.Count);
        });

    static void Common(System.Text.Json.Utf8JsonWriter w, ContentObjective o)
    {
        w.WriteString("content", o.Content);
        if (o.Mission is { } m) w.WriteString("mission", m.MissionID.ToString());
    }
}
