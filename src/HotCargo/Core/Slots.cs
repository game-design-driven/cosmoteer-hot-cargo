using System.Reflection;
using Cosmoteer.Data;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Random;

namespace HotCargo.Core;

/// <summary>
/// Spec 2613: a place where a C# area opens content by itself. Content fills the slot; the content load binds it. A slot that no content
/// fills, or that two handles fill, is a load error. So no C# code names content by a string.
/// </summary>
public abstract class ContentSlot
{
    /// <summary>The slot's path in <see cref="Slots"/> (for example "Rescue.Tow"), from the field that holds it.</summary>
    public string Name { get; internal set; } = "";

    private protected InvalidOperationException NotBound() => new($"the slot {Name} is not bound: the content did not load");
}

/// <summary>A mission that a C# area starts. Content fills it with <c>Offers.Slot</c> or <c>Offers.BoardSlot</c>.</summary>
public sealed class MissionSlot : ContentSlot
{
    /// <summary>Set by the content load: spawns the mission from the point and puts it into the log; false when it cannot place it.</summary>
    internal Func<SimRoot, Rand, Vector2, bool>? Bound;

    /// <summary>Set by the content load: the metatype of the mission that fills the slot.</summary>
    internal ID<MissionMetatype>? Metatype;

    /// <summary>True when the mission is the slot's mission (an offer or one in the log).</summary>
    public bool Fills(Mission mission) => mission.MetatypeID.Equals(Metatype ?? throw NotBound());

    /// <summary>Sim logic: starts the mission from the point. False when the mission cannot place its spawns (no mission then).</summary>
    public bool Start(SimRoot sim, Rand rand, Vector2 at) => (Bound ?? throw NotBound())(sim, rand, at);
}

/// <summary>A page that a C# area opens. Content fills it with the page's <c>Slot</c>.</summary>
public sealed class PageSlot : ContentSlot
{
    /// <summary>Set by the content load: the event ID of the page.</summary>
    internal string? Bound;

    /// <summary>The event ID of the page (Events.EventLibrary).</summary>
    public string EventId => Bound ?? throw NotBound();
}

/// <summary>Ships or objects that a C# area spawns. Content fills it with the spawn's <c>Slot</c>.</summary>
public sealed class SpawnSlot : ContentSlot
{
    /// <summary>Set by the content load: the generator of the spawn.</summary>
    internal Func<SimulationGenerator>? Bound;

    /// <summary>Sim logic: spawns the content around the point, at once and with the tags of the objects that exist.</summary>
    public void Spawn(SimRoot sim, Rand rand, Vector2 at) =>
        (Bound ?? throw NotBound())().Generate(sim, rand, loadInstantly: true, rootLoc: at, addExistingSpawnTags: true);
}

/// <summary>Spec 2613: the content slots of the C# areas, one nested class per feature. The content load finds every slot here.</summary>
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

    public static class Mayday
    {
        /// <summary>
        /// Spec 2430, 2431: the distress fight. C# picks the station that pays and spawns the victim of its faction with the tag
        /// hc_mayday_victim for this start only, then starts the mission at the station.
        /// </summary>
        public static readonly MissionSlot Distress = new();
    }

    public static class OffBooks
    {
        /// <summary>Spec 1804: the meet with the fence. C# starts it from the chooser's ship and finds the new fence by its tag.</summary>
        public static readonly MissionSlot Meet = new();
        /// <summary>Spec 1100: the corporate patrol of the fence's sting, at the fence.</summary>
        public static readonly SpawnSlot Sting = new();
    }

    public static class PayItForward
    {
        /// <summary>Spec 1369: the Wayfarers fleet that comes to outclassed players.</summary>
        public static readonly SpawnSlot Wayfarers = new();
        /// <summary>Spec 1370: the Wayfarers' hail.</summary>
        public static readonly PageSlot Hail = new();
    }

    public static class Relic
    {
        /// <summary>Spec 765: the run's relic ship, which the relic page opens at.</summary>
        public static readonly SpawnSlot Ship = new();
    }

    public static class Rescue
    {
        /// <summary>Spec 2351: the Rescue Beacon's tow. C# tags the firing ship hc_rescue_towed and starts the mission at the station.</summary>
        public static readonly MissionSlot Tow = new();
        /// <summary>Spec 2352: the tug that drags the towed ship.</summary>
        public static readonly SpawnSlot Tug = new();
    }

    public static class Scientist
    {
        /// <summary>Spec 491: the partner's duel offer when the scientist dies.</summary>
        public static readonly PageSlot Partner = new();
        /// <summary>Spec 491: the partner's page when the players win the duel.</summary>
        public static readonly PageSlot PartnerYield = new();
        /// <summary>Spec 491: the partner's ship.</summary>
        public static readonly SpawnSlot PartnerShip = new();
        /// <summary>Spec 495: the revenge fleet's hail.</summary>
        public static readonly PageSlot Revenge = new();
        /// <summary>Spec 495: the revenge fleet.</summary>
        public static readonly SpawnSlot RevengeFleet = new();
    }

    public static class StationAttack
    {
        /// <summary>Spec 91: the raiders beside the attacked station.</summary>
        public static readonly SpawnSlot Raiders = new();
        /// <summary>Spec 91: the attacked station's hail.</summary>
        public static readonly PageSlot Hail = new();
    }

    /// <summary>Every slot, in a fixed order (nested class, then field, by name), with its name set.</summary>
    internal static IReadOnlyList<ContentSlot> All { get; } =
    [
        .. typeof(Slots).GetNestedTypes().OrderBy(t => t.Name, StringComparer.Ordinal).SelectMany(area => area
            .GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType.IsAssignableTo(typeof(ContentSlot))).OrderBy(f => f.Name, StringComparer.Ordinal)
            .Select(f =>
            {
                var slot = (ContentSlot)f.GetValue(null)!;
                slot.Name = $"{area.Name}.{f.Name}";
                return slot;
            })),
    ];
}
