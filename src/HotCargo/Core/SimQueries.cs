using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Modes;
using Cosmoteer.Resources;
using Cosmoteer.Ships.Crew.Jobs;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Ships.Parts.Logic;
using Cosmoteer.Ships.Parts.Resources;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Stasis;
using Halfling.Geometry;

namespace HotCargo.Core;

/// <summary>Shared lookups in a simulation. All results come in a stable order, so sim logic stays deterministic.</summary>
public static class SimQueries
{
    /// <summary>Career sims always have a game. A missing one is a bug, so it throws.</summary>
    public static GameRoot RequireGame(this SimRoot sim) => sim.Game ?? throw new InvalidOperationException("sim has no game");

    public static ObjectID NodeId(this SimRoot sim) => (sim.MapNode ?? throw new InvalidOperationException("sim has no map node")).UniqueID;

    public static bool HasTag(this Ship ship, ID<SimObjectSpawner> tag) => ship.Tags?.Contains(tag) == true;

    /// <summary>
    /// The unit price of a delivered station trade: the price of the crew job, which the job paid (ResourceTransferJob delivery).
    /// Without the job (it can end with the delivery), the current station price, with every price patch (faction markup, rival fence premium).
    /// </summary>
    public static int? TradeUnitPrice(SimModeManager mode, TradeType trade, ID<Cosmoteer.Resources.ResourceRules> resource, Cosmoteer.Crew.CrewSoul crew, Ship? source, Ship? sink) =>
        (crew.Job, trade) switch
        {
            (Cosmoteer.Ships.Crew.Jobs.ResourceTransferJob job, _) => job.PricePerResource,
            (_, TradeType.Sell) => mode.GetResourceSellRefund(resource, sink?.Metadata.PlayerIndex),
            (_, TradeType.Buy) => mode.GetResourceBuyCost(resource, source?.Metadata.PlayerIndex),
            _ => null,
        };

    /// <summary>
    /// Removes the ship from the sim at the end of this step (sim.EnqueueDeterministic), as a ship that left. Two mod paths can queue the
    /// same ship in one tick (a flee, a hire that leaves, a pursuit removal); vanilla Remove throws for a ship that is gone, so the second
    /// does nothing.
    /// </summary>
    public static void RemoveLater(this SimRoot sim, Ship ship) =>
        sim.EnqueueDeterministic(ship.UniqueID, () => { if (sim.Ships.Contains(ship)) sim.Ships.Remove(ship, dispose: true, handleLostShip: false); });

    /// <summary>True when a stored ship reference is still a live ship in the same system as <paramref name="self"/>. A ship in jump limbo has no sim.</summary>
    public static bool IsLiveWith(this Ship other, Ship self) => !other.IsDisposed && !other.IsJunk && other.Sim is not null && other.Sim == self.Sim;

    /// <summary>Spawn tags of a ship in stasis. Ships spawned into stasis and ships that entered stasis use different spawner types.</summary>
    public static HashSet<ID<SimObjectSpawner>>? StasisTags(StasisSpawner s) => s switch
    {
        StasisShipSpawner ss => ss.Tags,
        SimStasisManager.SerializedStasisShip ser => ser.Tags,
        _ => null,
    };

    public static bool HasTag(this StasisSpawner s, ID<SimObjectSpawner> tag) => StasisTags(s)?.Contains(tag) == true;

    /// <summary>
    /// Spec 1512. Where a mission target ship is in the sim: the live ship's DetWorldCenter, else its stasis spawner. Null when it is
    /// in neither. Use it in sim logic instead of ObjectiveTargetShip.Location: that reads Ship.Location, the scene node position
    /// that rendering moves, so it differs between machines (playtest 2026-11-15, convoy ambush desync).
    /// </summary>
    public static Vector2? DetLocation(this Cosmoteer.Modes.Career.Missions.Objectives.ObjectiveTargetShip target) =>
        target.TargetShip?.DetWorldCenter ?? target.TargetSpawner?.Location;

    /// <summary>A ship with a spawn tag, live (Live is set) or in stasis.</summary>
    public readonly record struct TaggedShip(ObjectID Id, int PlayerIndex, Vector2 Location, Ship? Live);

    /// <summary>Live ships with the tag in sim order (wrecks left out), then ships in stasis by ID.</summary>
    static readonly Comparer<TaggedShip> StasisOrder = Comparer<TaggedShip>.Create((a, b) => Comparer<ObjectID>.Default.Compare(a.Id, b.Id));

    public static List<TaggedShip> TaggedShips(SimRoot sim, ID<SimObjectSpawner> tag)
    {
        var result = new List<TaggedShip>();
        for (int i = 0; i < sim.Ships.Count; i++)
        {
            var ship = sim.Ships[i];
            if (ship.HasTag(tag) && !ship.IsJunk) result.Add(new(ship.UniqueID, ship.Metadata.PlayerIndex, ship.DetWorldCenter, ship));
        }
        // Filter first, then sort only the matches by ID (spec 873). IDs are unique, so the order equals a sort of all spawners.
        int live = result.Count;
        foreach (StasisSpawner s in sim.Stasis)
            if (s.HasTag(tag)) result.Add(new(s.ReservedObjectID, s.ObjectAllegiance, s.Location, null));
        result.Sort(live, result.Count - live, StasisOrder);
        return result;
    }

    /// <summary>Mean position of the significant human ships, or null when there are none.</summary>
    public static Vector2? FleetCenter(SimRoot sim)
    {
        Vector2 sum = Vector2.Zero;
        int count = 0;
        foreach (var h in sim.Ships.HumanPlayerSignificantShips) { sum += h.DetWorldCenter; count++; }
        return count == 0 ? null : sum / count;
    }

    /// <summary>
    /// Spec 2241. The player ship that a spawn for the players goes near: the highest weight, then the lowest player index, then the
    /// lowest ID. Not the fleet center: in co-op the players can be far apart, and vanilla puts what spawns far from every player ship
    /// into stasis (out of the live range). Null when the players have no ship in this system.
    /// </summary>
    public static Ship? AnchorShip(SimRoot sim, Func<Ship, float>? weight = null) =>
        sim.Ships.HumanPlayerSignificantShips.OrderByDescending(s => weight?.Invoke(s) ?? 0f)
            .ThenBy(s => s.Metadata.PlayerIndex).ThenBy(s => s.UniqueID).FirstOrDefault();

    /// <summary>The human ship of the lowest player index with the lowest ID. Null when the players have no ship in this system.</summary>
    public static Ship? FirstHumanShip(SimRoot sim) =>
        sim.Ships.HumanPlayerShips.OrderBy(s => s.Metadata.PlayerIndex).ThenBy(s => s.UniqueID).FirstOrDefault();

    /// <summary>Drops exactly <paramref name="amount"/> as loose nuggets just outside a circle (a ship's hull), with no drop roll.</summary>
    public static void DropLoose(SimRoot sim, Vector2 center, float radius, ID<Cosmoteer.Resources.ResourceRules> resource, int amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "must be above 0");
        var rect = new RotRect(center + new Vector2(radius + 30f, 0f), new Vector2(40f, 40f), Direction.Zero);
        sim.Nuggets.DropNuggets(resource, amount, rect, Vector2.Zero, randomVelocity: true);
    }

    /// <summary>The significant human ship nearest to a point, or null when the players have none in this system.</summary>
    public static Ship? NearestHumanShip(SimRoot sim, Vector2 at) =>
        sim.Ships.HumanPlayerSignificantShips.MinBy(s => s.DetWorldCenter.DistanceSquaredTo(at));

    static readonly ID<ResourceRules> TechResourceId = new("yarden_zamir.stolen_tech");
    static ShipRules? _watchedSuppliesRules; // static-state: process-lifetime ShipRules cache for WatchedSupplies
    static HashSet<ID<ResourceRules>> _watchedSupplies = []; // static-state: process-lifetime ShipRules cache for WatchedSupplies

    /// <summary>
    /// Supplies that ship parts burn in operation: every resource consumed by a ResourceConsumer component on a non-factory part
    /// (excluding stolen tech). Cached per ShipRules instance.
    /// </summary>
    public static IReadOnlySet<ID<ResourceRules>> WatchedSupplies(ShipRules rules)
    {
        if (rules == _watchedSuppliesRules) return _watchedSupplies;
        var set = new HashSet<ID<ResourceRules>>();
        foreach (var part in rules.Parts)
        {
            if (part.TypeCategories?.Any(c => c.ToString().StartsWith("provides_", StringComparison.Ordinal)) == true) continue;
            AddConsumedResources(part.Components, set);
        }
        set.Remove(TechResourceId);
        _watchedSuppliesRules = rules;
        _watchedSupplies = set;
        Log.Info($"ux: watched supplies: {string.Join(", ", set.Select(id => id.ToString()).Order())}");
        return set;
    }

    /// <summary>Adds every resource consumed by a ResourceConsumer component, including inside toggled component sets.</summary>
    public static void AddConsumedResources(IEnumerable<PartComponentRules> components, HashSet<ID<ResourceRules>> set)
    {
        foreach (var c in components)
        {
            if (c is ResourceConsumerRules consumer) set.Add(consumer.ResourceType);
            else if (c is PartToggledComponentsRules toggled) AddConsumedResources(toggled.Components, set);
        }
    }

    /// <summary>
    /// Issue 350: deletes the crew aboard the ship that have no home ship and that the game culls (SimModeManager.AllowCullHomelessCrew;
    /// in a career: crew of no human player on a wreck). Vanilla culls them one at a time in HomelessJob.GetDestination, but only while
    /// the ship is a wreck. Call this before a change makes the ship a live ship again (an owner change, a weld merge): on a live ship
    /// the game never culls them, and they wander there for good.
    /// </summary>
    public static void CullHomeless(Ship ship)
    {
        var mode = ship.Sim?.Mode ?? throw new InvalidOperationException($"{ship.Metadata.PlainShipName} has no sim");
        foreach (var soul in ship.Crew.OnShipUnassigned.Select(c => c.Soul).Where(s => s.HomeShip is null && mode.AllowCullHomelessCrew(s))
                     .OrderBy(s => s.UniqueID).ToList())
            soul.Delete(killed: true);
    }
}
