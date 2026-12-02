using System.Reflection;
using Cosmoteer.Data;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Random;

namespace HotCargo.Core;

/// <summary>
/// Spec 2613: a content mission that a C# area starts by itself. Content fills the slot with <c>Offers.Slot</c>; the content load binds
/// it. A slot that no mission fills, or that two missions fill, is a load error.
/// </summary>
public sealed class MissionSlot
{
    /// <summary>The slot's path in <see cref="Slots"/> (for example "Rescue.Tow"), from the field that holds it.</summary>
    public string Name { get; internal set; } = "";

    /// <summary>Set by the content load: spawns the mission from the point and puts it into the log; false when it cannot place it.</summary>
    internal Func<SimRoot, Rand, Vector2, bool>? Bound;

    /// <summary>Set by the content load: the metatype of the mission that fills the slot.</summary>
    internal ID<MissionMetatype>? Metatype;

    /// <summary>True when the mission is the slot's mission (an offer or one in the log).</summary>
    public bool Fills(Mission mission) =>
        mission.MetatypeID.Equals(Metatype ?? throw new InvalidOperationException($"the mission slot {Name} is not bound: the content did not load"));

    /// <summary>Sim logic: starts the mission from the point. False when the mission cannot place its spawns (no mission then).</summary>
    public bool Start(SimRoot sim, Rand rand, Vector2 at) =>
        (Bound ?? throw new InvalidOperationException($"the mission slot {Name} is not bound: the content did not load"))(sim, rand, at);
}

/// <summary>Spec 2613: the mission slots of the C# areas, one nested class per area. The content load finds every slot here.</summary>
public static class Slots
{
    public static class Debt
    {
        /// <summary>Spec 1422: Collect a Debt. C# picks a trade station of the lender and offers the job there; its money pays the debt.</summary>
        public static readonly MissionSlot Collect = new();
    }

    public static class Journey
    {
        /// <summary>Spec 1, 6: the log mission that points to the Buyer. C# spawns the Buyer station and starts the mission at it.</summary>
        public static readonly MissionSlot Buyer = new();
    }

    public static class Rescue
    {
        /// <summary>Spec 2351: the Rescue Beacon's tow. C# tags the firing ship hc_rescue_towed and starts the mission at the station.</summary>
        public static readonly MissionSlot Tow = new();
    }

    /// <summary>Every slot, in a fixed order (nested class, then field, by name), with its name set.</summary>
    internal static IReadOnlyList<MissionSlot> All { get; } =
    [
        .. typeof(Slots).GetNestedTypes().OrderBy(t => t.Name, StringComparer.Ordinal).SelectMany(area => area
            .GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(MissionSlot)).OrderBy(f => f.Name, StringComparer.Ordinal)
            .Select(f =>
            {
                var slot = (MissionSlot)f.GetValue(null)!;
                slot.Name = $"{area.Name}.{f.Name}";
                return slot;
            })),
    ];
}
