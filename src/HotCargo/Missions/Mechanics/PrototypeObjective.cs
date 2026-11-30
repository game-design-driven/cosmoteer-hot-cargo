using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.GalaxyMap;
using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling;
using Halfling.Geometry;
using Halfling.PortableHashing;
using Halfling.Random;
using Halfling.Serialization;
using Halfling.Serialization.Generic;
using HotCargo.Core;

namespace HotCargo.Missions.Mechanics;

/// <summary>
/// Rules type "HotCargoPrototype" (spec 133): a pirate ship carries a Prototype Core part. Recover it intact.
/// The core goes onto the carrier's hull the first time the carrier is live after the players accept (ships in stasis have no parts).
/// Spec 1108: the core is a real part. Cut off, it floats as a piece of debris like any part that loses its connection, and the objective
/// follows it. The players salvage it the vanilla way (a salvage beam, or crew that deconstruct it): then one CargoResource unit always
/// drops loose at its place, whatever the economy difficulty (<see cref="CoreSalvaged"/>). A carrier that surrenders jettisons it.
/// Recovered: a ship of the players holds the unit. Failed: the core part is destroyed, the ship that holds it is gone, or the loose unit
/// is gone and no ship of the players took it.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoPrototype")]
internal sealed class PrototypeObjective : Objective, IMissionMarkers
{
    public static readonly ID<PartRules> CoreId = new("yarden_zamir.prototype_core");

    [ReflectiveSerialization(Explicit = true)]
    [SerialDerivedType(TypeName = "HotCargoPrototype")]
    [TrackMultipleReferences]
    [ReflectivePortableHashing(Explicit = true)]
    public sealed class Spawner : ObjectiveSpawner
    {
        [Serialize, PortableHash] public SpawnedObjectSearch CarrierTag = null!;
        /// <summary>A POI that marks the search area. The objective reveals it on acceptance.</summary>
        [Serialize(Optional = true), PortableHash] public SpawnedObjectSearch? AreaTag;
        [Serialize(Optional = true), PortableHash] public int TierOffset;
        /// <summary>The item that the salvaged core becomes (spec 1108). A hand-over step after this one delivers it.</summary>
        [Serialize(Optional = true), PortableHash] public ID<ResourceRules>? CargoResource;

        public override Objective? CreateObjectiveImpl(SimRoot sim, Mission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, out bool invalid)
        {
            invalid = !objects.TryFindObject(CarrierTag, loc, rand, out var carrier);
            if (invalid) return null;
            SimSpawner.SpawnedObject? area = null;
            if (AreaTag is not null && !objects.TryFindObject(AreaTag, loc, rand, out area)) { invalid = true; return null; }
            ObjectID id = carrier!.UniqueID ?? throw new InvalidOperationException($"carrier tag {CarrierTag} found an object without an ID");
            int tier = Math.Max(1, ((CareerSimModeManager)sim.Mode).TierFields.GetTier(carrier.Location.Center) + TierOffset);
            return new PrototypeObjective(new HullRef(sim, id), tier) { AreaPoiId = area?.UniqueID, CargoResource = CargoResource };
        }
    }

    /// <summary>The ship that holds the core now. It changes when the carrier breaks apart.</summary>
    [Serialize] public HullRef Holder { get; private set; }
    [Serialize] public int Tier { get; private set; }
    [Serialize(Optional = true)] public ObjectID? AreaPoiId { get; private set; }

    IEnumerable<ObjectID> IMissionMarkers.MarkerIds => AreaPoiId is { } id ? [id] : [];
    /// <summary>Cell of the core part in its ship. Null until the core is on the hull.</summary>
    [Serialize(Optional = true)] public IntVector2? CoreCell { get; private set; }
    [Serialize(Optional = true)] public Vector2? LastCoreLocation { get; private set; }
    [Serialize(Optional = true)] public ID<ResourceRules>? CargoResource { get; private set; }
    /// <summary>Spec 1108: true once the core is loose cargo (salvaged or jettisoned). The objective then waits for a ship of the players to take it.</summary>
    [Serialize(Optional = true)] public bool Loose { get; private set; }
    /// <summary>Where the unit dropped.</summary>
    [Serialize(Optional = true)] public Vector2? LooseAt { get; private set; }
    /// <summary>Units of CargoResource that the players' ships held when the core dropped. One more completes the objective.</summary>
    [Serialize(Optional = true)] public int HeldAtDrop { get; private set; }

    public override string ScriptTypeName => "HotCargoPrototype";

    public PrototypeObjective(HullRef holder, int tier)
    {
        Holder = holder ?? throw new ArgumentNullException(nameof(holder));
        Tier = tier;
    }

    [GenericConstructor]
    PrototypeObjective(GenericSerialReader reader)
    {
        Holder = null!;
        reader.ReflectiveRead(this);
    }

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        Holder.ShipId.GetIntegrityHash(iHash);
        (CoreCell?.X ?? -9999).GetIntegrityHash(iHash);
        (CoreCell?.Y ?? -9999).GetIntegrityHash(iHash);
        Loose.GetIntegrityHash(iHash);
    }

    public override Range<int>? GetTierRange(SimRoot curSim) => Tier;

    public override MapNode? GetFirstMapNode(GameRoot game) => game.Map.Nodes[Holder.NodeId];

    /// <summary>The carrier's search area; once the core is loose, the loose unit (sim state only, spec 2293).</summary>
    public override Circle? GetAreaLocation(GameRoot game)
    {
        if (Completion != CompletionState.InProgress) return null;
        if (!Loose) return Holder.Location(game.Sim) is { } at ? new Circle(at, 1500f) : null;
        return Holder.InSystem(game.Sim) && (LooseUnit(game.Sim!)?.DetWorldLocation ?? LooseAt) is { } unit ? new Circle(unit, 300f) : null;
    }

    public override bool IsShipAssociated(MetaShip ship) => Completion == CompletionState.InProgress && ship.UniqueID == Holder.ShipId;

    public override bool IsPOIAssociated(POIDoodad poi) => Completion == CompletionState.InProgress && poi.UniqueID == AreaPoiId;

    public override void GetStringArgs(Dictionary<string, object?> args, GameRoot game)
    {
        base.GetStringArgs(args, game);
        args["target_ship"] = Holder.XmlName(game);
    }

    /// <summary>Spec 2292: a click shows the carrier, its area marker or its place, also while it is in stasis or in another system.</summary>
    /// <summary>Spec 2292: where the objective is, for the click on its line.</summary>
    internal FocusTarget Where(GameRoot game) => new(Holder.NodeId, Holder.Live(game.Sim), AreaPoiId, Holder.Location(game.Sim));

    public override bool CanFocusDisplayLine(GameRoot game) => MissionFocus.CanFocus(game, Where(game));

    public override void OnDisplayLineFocused(GameRoot game) => MissionFocus.Focus(game, Where(game));

    public override void GetDisplayLinesImpl(List<DisplayLine> lines, GameRoot game, CompletionState parentState) =>
        lines.Add(new DisplayLine
        {
            Text = Completion == CompletionState.Failed ? Strings.KeyString("HotCargoMechanics/CoreLost")
                : Loose && Completion == CompletionState.InProgress ? Strings.KeyString("HotCargoMechanics/CoreLoose")
                : Strings.KeyStringFmt("HotCargoMechanics/CoreFmt", Holder.XmlName(game)),
            State = Completion,
            CanFocus = CanFocusDisplayLine,
            OnFocused = OnDisplayLineFocused,
        });

    EventHandler<SimRoot>? _tick;

    public override void RegisterEvents(GameRoot game, bool isLoading)
    {
        if (AreaPoiId is { } poiId && game.Sim?.Doodads[poiId] is POIDoodad poi) poi.IsUndiscovered = false;
        game.EventHub.Tick += _tick ??= Errors.Guarded<SimRoot>("prototype tick", OnTick);
    }

    public override void UnregisterEvents(GameRoot game) => game.EventHub.Tick -= _tick;

    void OnTick(object? sender, SimRoot sim)
    {
        if (Mission is null || Completion != CompletionState.InProgress || sim != Mission.Game.Sim || !Holder.InSystem(sim)) return;
        if (Loose) { WatchLoose(sim); return; }
        if (!Holder.Exists(sim)) { Lose("the ship that held the core is gone"); return; }
        if (Holder.Live(sim) is not { } holder) return;
        if (CoreCell is null) { Install(sim, holder); return; }
        Part? core = FindCore(sim, ref holder);
        if (core is null) { Lose("the core part was destroyed"); return; }
        LastCoreLocation = holder.DetTransformPointToWorld(core.LocalCenter);
        // A carrier that surrendered jettisons the core at once: without a faction it leaves the system soon after (AIExitSectorModule).
        if (((CareerSimModeManager)sim.Mode).SurrenderedAIs.Contains(holder.UniqueID))
        {
            holder.Parts.RemovePart(core, PartsManager.CrewAction.None, destroyed: false, removeDoors: true);
            Drop(sim, holder.DetWorldCenter, holder.DetWorldBoundingCircle.Radius, $"{holder.Metadata.PlainShipName} surrendered and jettisoned it");
        }
    }

    /// <summary>The unit of CargoResource that the players' ships hold now, stored or carried by crew.</summary>
    int HeldByPlayers(SimRoot sim) => CargoResource is { } item
        ? sim.Ships.HumanPlayerShips.Sum(s => s.Resources.GetResourceTotal(item, includeStored: true, includeCarried: true)) : 0;

    /// <summary>A loose unit of CargoResource in this system: the nearest to where the core dropped.</summary>
    Cosmoteer.Resources.Nugget? LooseUnit(SimRoot sim)
    {
        if (CargoResource is not { } item) return null;
        Cosmoteer.Resources.Nugget? best = null;
        for (int i = 0; i < sim.Nuggets.Count; i++)
        {
            var n = sim.Nuggets[i];
            if (n.ResourceType == item && (best is null || n.DetWorldLocation.DistanceTo(LooseAt ?? n.DetWorldLocation) < best.DetWorldLocation.DistanceTo(LooseAt ?? best.DetWorldLocation))) best = n;
        }
        return best;
    }

    /// <summary>
    /// Spec 1108: the core became loose cargo. One unit of CargoResource drops just outside the circle, with no drop roll; without a
    /// CargoResource the objective completes at once. Sim only.
    /// </summary>
    void Drop(SimRoot sim, Vector2 center, float radius, string why)
    {
        if (CargoResource is not { } item)
        {
            Log.Info($"prototype core recovered: {why}");
            Complete();
            return;
        }
        HeldAtDrop = HeldByPlayers(sim);
        SimQueries.DropLoose(sim, center, radius, item, 1);
        Loose = true;
        LooseAt = center;
        Log.Info($"prototype core loose at {center}: {why}");
        OnDisplayLinesChanged();
    }

    /// <summary>Spec 1108: a ship of the players took the loose unit: recovered. The unit is gone and nobody took it: lost.</summary>
    void WatchLoose(SimRoot sim)
    {
        int held = HeldByPlayers(sim);
        if (held > HeldAtDrop)
        {
            Log.Info($"prototype core recovered: the players hold it ({held})");
            Complete();
            return;
        }
        if (LooseUnit(sim) is null) Lose("the loose core is gone and no ship of the players took it");
    }

    /// <summary>
    /// Spec 1108: the core part was salvaged (vanilla PartFlags.Salvaged when the last hit is salvage damage), on any ship, also a piece
    /// that broke off. The objective whose core it is drops its unit there. Runs in the sim, in the part's removal.
    /// </summary>
    internal static void CoreSalvaged(Ship ship, Part part)
    {
        if (Run.Current is not { } run || ship.Sim is not { } sim) return;
        Vector2 at = ship.DetTransformPointToWorld(part.LocalCenter);
        var found = new List<PrototypeObjective>();
        foreach (Mission m in run.Mode.Missions)
            if (m.Completion == CompletionState.InProgress) m.GetObjectives(found);
        // The core keeps its cell when the carrier breaks apart; the place tells two cores apart.
        if (found.Where(o => o.Completion == CompletionState.InProgress && !o.Loose && o.CoreCell == part.Location
                && (o.LastCoreLocation ?? at).DistanceTo(at) <= 200f).OrderBy(o => (o.LastCoreLocation ?? at).DistanceTo(at)).FirstOrDefault() is not { } objective)
            return;
        objective.Drop(sim, at, 0f, $"salvaged from {ship.Metadata.PlainShipName}");
    }

    /// <summary>
    /// Puts the core on the hull at a spot that the crew reach (a door, so they repair it), else at any free spot: the core has no function
    /// and only needs to survive (its rules ask for no door access). Limit: on the fallback spot the crew cannot repair the core; revisit if
    /// players see cores break where crew could have repaired them.
    /// </summary>
    internal static void PutCore(Ship holder)
    {
        var rules = holder.Rules.PartsByID[CoreId];
        if (Tech.StartingVault.PlaceOutside(holder, rules, requireCrewPath: true) is null)
            Tech.StartingVault.PlaceOutside(holder, rules, requireCrewPath: false);
    }

    /// <summary>
    /// Puts the core on the carrier's hull. A carrier that is already a wreck (the players broke it before they accepted) cannot take it,
    /// so the mission fails at once.
    /// Limit: the instant build also repairs other damage on the carrier. Revisit if players see a damaged carrier heal when they arrive.
    /// </summary>
    void Install(SimRoot sim, Ship holder)
    {
        if (holder.IsJunk || holder.IsHumanPlayerShip) { Lose("the carrier was wrecked before the core was aboard"); return; }
        PutCore(holder);
        Part core = holder.Parts.Where(p => p.Rules.ID == CoreId).OrderBy(p => p.Location.Y).ThenBy(p => p.Location.X).LastOrDefault()
            ?? throw new InvalidOperationException($"prototype core did not build on {holder.Metadata.PlainShipName}");
        CoreCell = core.Location;
        LastCoreLocation = holder.DetTransformPointToWorld(core.LocalCenter);
        Log.Info($"prototype core installed on {holder.Metadata.PlainShipName} at {core.Location}");
        OnDisplayLinesChanged();
    }

    /// <summary>
    /// The core part on the holder. After a split the part sits on a new ship at the same cell; the holder then moves to that ship.
    /// </summary>
    Part? FindCore(SimRoot sim, ref Ship holder)
    {
        IntVector2 cell = CoreCell ?? throw new InvalidOperationException("core is not installed");
        if (CoreAt(holder, cell) is { } here) return here;
        Vector2 last = LastCoreLocation ?? holder.DetWorldCenter;
        for (int i = 0; i < sim.Ships.Count; i++)
        {
            Ship s = sim.Ships[i];
            if (s == holder || CoreAt(s, cell) is not { } part) continue;
            if (s.DetTransformPointToWorld(part.LocalCenter).DistanceTo(last) > 200f) continue;
            Log.Info($"prototype core moved with a split from {holder.Metadata.PlainShipName} to {s.Metadata.PlainShipName}");
            Holder.ShipId = s.UniqueID;
            holder = s;
            return part;
        }
        return null;
    }

    static Part? CoreAt(Ship ship, IntVector2 cell) =>
        ship.Parts[cell] is { } p && p.Rules.ID == CoreId && p.Location == cell && p.Health > 0 ? p : null;

    public override bool CheckExpired(GameRoot game) => Completion == CompletionState.Failed || !Loose && !Holder.Exists(game.Sim);

    void Lose(string why)
    {
        Log.Info($"prototype mission failed: {why}");
        Fail();
    }

    public override int GetTypeIntegrityHash() => 0x4843_5052; // "HCPR"
}

/// <summary>Spec 1108: vanilla removes a part whose health ends, salvaged or destroyed, here. A salvaged Prototype Core drops its unit.</summary>
[HarmonyLib.HarmonyPatch(typeof(PartsManager), "OnPartDestroyed")]
static class PrototypeCoreSalvagedPatch
{
    static void Postfix(PartsManager __instance, object? sender)
    {
        if (sender is not Part part || part.Rules.ID != PrototypeObjective.CoreId || !part.Flags.HasFlag(PartFlags.Salvaged)) return;
        Errors.Guard("prototype core salvaged", () => PrototypeObjective.CoreSalvaged(__instance.Ship, part));
    }
}
