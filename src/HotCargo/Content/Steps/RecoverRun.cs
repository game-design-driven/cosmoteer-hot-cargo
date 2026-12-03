using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Halfling.Geometry;
using Halfling.Serialization;
using HotCargo.Core;
using HotCargo.Missions;

namespace HotCargo.Content;

/// <summary>
/// Spec 133, 1108, 2632: the runtime of <see cref="RecoverStep"/> (Prototype Retrieval). Ships in stasis have no parts, so the part goes
/// on the hull the first time the ship is live. The part is a real part: cut off, it floats as a piece of debris, and the run follows it.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoRecover")]
internal sealed class RecoverRun : StepRun<RecoverStep>
{
    /// <summary>The map circle around the ship, and around the loose unit.</summary>
    const float AreaRadius = 1500f, LooseRadius = 300f;
    /// <summary>A part at the same cell on another ship within this distance of its last place moved there with a split.</summary>
    const float SplitDistance = 200f;

    /// <summary>The ship that holds the part now. It changes when the ship breaks apart.</summary>
    [Serialize] public ObjectID HolderId { get; private set; }
    /// <summary>The cell of the part in its ship. Null until the part is on the hull.</summary>
    [Serialize(Optional = true)] public IntVector2? PartCell { get; private set; }
    [Serialize(Optional = true)] public Vector2? LastPartLocation { get; private set; }
    /// <summary>Spec 1108: one unit of the item dropped loose (salvaged or jettisoned). The run waits for a ship of the players to take it.</summary>
    [Serialize(Optional = true)] public Vector2? LooseAt { get; private set; }
    /// <summary>Units of the item that the players' ships held when the unit dropped. One more completes the step.</summary>
    [Serialize(Optional = true)] public int HeldAtDrop { get; private set; }

    bool Loose => LooseAt is not null;

    static ID<ResourceRules> ItemOf(StepContext c) => new(Def(c).Item.Value);

    IEnumerable<ObjectID> AreaMarkers(StepContext c) => Def(c).Area is { } area ? c.Mission.SpawnOf(area).Markers : [];

    internal override void Start(StepContext c)
    {
        HolderId = MeetRun.ShipOf(c, Def(c).From).ShipID;
        foreach (var id in AreaMarkers(c))
            if (c.Sim.Doodads[id] is POIDoodad poi) poi.IsUndiscovered = false;
    }

    /// <summary>The ship that holds the part is no longer in the mission's system, live or in stasis, and the part is not loose yet.</summary>
    internal bool Gone(ContentObjective mission, GameRoot game) =>
        !Loose && game.Sim is { } sim && sim.NodeId().Equals(mission.NodeId) && sim.Ships[HolderId] is null && sim.Stasis[HolderId] is null;

    internal override Vector2? Tick(StepContext c)
    {
        var d = Def(c);
        if (Loose)
        {
            if (Held(c.Sim, ItemOf(c)) > HeldAtDrop)
            {
                Log.Info($"content recover {c.Step.Name}: the players hold {d.Item.Value}");
                return LooseAt;
            }
            if (LooseUnit(c) is null) Lose(c, "the loose unit is gone and no ship of the players took it");
            return null;
        }
        if (Gone(c.Mission, c.Game))
        {
            Lose(c, "the ship that held the part is gone");
            return null;
        }
        if (c.Sim.Ships[HolderId] is not { } holder) return null;
        if (PartCell is null)
        {
            Install(c, holder);
            return null;
        }
        if (FindPart(c, ref holder) is not { } part)
        {
            Lose(c, "the part was destroyed");
            return null;
        }
        LastPartLocation = holder.DetTransformPointToWorld(part.LocalCenter);
        // A ship that surrendered jettisons the part at once: without a faction it leaves the system soon after (AIExitSectorModule).
        if (((CareerSimModeManager)c.Sim.Mode).SurrenderedAIs.Contains(holder.UniqueID))
        {
            holder.Parts.RemovePart(part, PartsManager.CrewAction.None, destroyed: false, removeDoors: true);
            Drop(c, holder.DetWorldCenter, holder.DetWorldBoundingCircle.Radius, $"{holder.Metadata.PlainShipName} surrendered and jettisoned it");
        }
        return null;
    }

    void Lose(StepContext c, string why)
    {
        Log.Info($"content recover {c.Step.Name}: {why}");
        c.Mission.Fail(c.Game, "item_lost", Def(c).LostText, targetLost: true);
    }

    /// <summary>The units of the item that the players' ships hold now, stored or carried by crew.</summary>
    static int Held(SimRoot sim, ID<ResourceRules> item) =>
        sim.Ships.HumanPlayerShips.Sum(s => s.Resources.GetResourceTotal(item, includeStored: true, includeCarried: true));

    /// <summary>A loose unit of the item in this system: the nearest to where it dropped.</summary>
    Cosmoteer.Resources.Nugget? LooseUnit(StepContext c)
    {
        var item = ItemOf(c);
        Vector2 at = LooseAt ?? throw new InvalidOperationException($"{c.Step.Name}: nothing dropped yet");
        Cosmoteer.Resources.Nugget? best = null;
        for (int i = 0; i < c.Sim.Nuggets.Count; i++)
        {
            var n = c.Sim.Nuggets[i];
            if (n.ResourceType == item && (best is null || n.DetWorldLocation.DistanceTo(at) < best.DetWorldLocation.DistanceTo(at))) best = n;
        }
        return best;
    }

    /// <summary>Spec 1108: one unit of the item drops just outside the circle, with no drop roll (the economy difficulty scales vanilla drops).</summary>
    void Drop(StepContext c, Vector2 center, float radius, string why)
    {
        HeldAtDrop = Held(c.Sim, ItemOf(c));
        SimQueries.DropLoose(c.Sim, center, radius, ItemOf(c), 1);
        LooseAt = center;
        Log.Info($"content recover {c.Step.Name}: the unit is loose at {center}: {why}");
        c.Track.Changed();
    }

    /// <summary>
    /// Puts the part on the hull at a spot that the crew reach (a door, so they repair it), else at any free spot: the part has no function
    /// and only needs to survive. Limit: on the fallback spot the crew cannot repair the part; revisit if players see parts break where crew
    /// could have repaired them.
    /// </summary>
    internal static void PutPart(Ship holder, PartId id)
    {
        var rules = holder.Rules.PartsByID[new ID<PartRules>(id.Value)];
        if (Tech.StartingVault.PlaceOutside(holder, rules, requireCrewPath: true) is null)
            Tech.StartingVault.PlaceOutside(holder, rules, requireCrewPath: false);
    }

    /// <summary>
    /// Puts the part on the ship's hull. A ship that is already a wreck (the players broke it before they accepted) cannot take it, so the
    /// mission fails at once. Limit: the instant build also repairs other damage on the ship. Revisit if players see a damaged carrier heal.
    /// </summary>
    void Install(StepContext c, Ship holder)
    {
        if (holder.IsJunk || holder.IsHumanPlayerShip)
        {
            Lose(c, "the ship was wrecked before the part was aboard");
            return;
        }
        var id = new ID<PartRules>(Def(c).Part.Value);
        PutPart(holder, Def(c).Part);
        Part part = holder.Parts.Where(p => p.Rules.ID == id).OrderBy(p => p.Location.Y).ThenBy(p => p.Location.X).LastOrDefault()
            ?? throw new InvalidOperationException($"{c.Step.Name}: {id} did not build on {holder.Metadata.PlainShipName}");
        PartCell = part.Location;
        LastPartLocation = holder.DetTransformPointToWorld(part.LocalCenter);
        Log.Info($"content recover {c.Step.Name}: {id} installed on {holder.Metadata.PlainShipName} at {part.Location}");
        c.Track.Changed();
    }

    /// <summary>The part on the holder. After a split the part sits on a new ship at the same cell; the holder then moves to that ship.</summary>
    Part? FindPart(StepContext c, ref Ship holder)
    {
        IntVector2 cell = PartCell ?? throw new InvalidOperationException($"{c.Step.Name}: the part is not installed");
        var id = new ID<PartRules>(Def(c).Part.Value);
        if (PartAt(holder, cell, id) is { } here) return here;
        Vector2 last = LastPartLocation ?? holder.DetWorldCenter;
        for (int i = 0; i < c.Sim.Ships.Count; i++)
        {
            Ship s = c.Sim.Ships[i];
            if (s == holder || PartAt(s, cell, id) is not { } part || s.DetTransformPointToWorld(part.LocalCenter).DistanceTo(last) > SplitDistance) continue;
            Log.Info($"content recover {c.Step.Name}: the part moved with a split from {holder.Metadata.PlainShipName} to {s.Metadata.PlainShipName}");
            HolderId = s.UniqueID;
            holder = s;
            return part;
        }
        return null;
    }

    static Part? PartAt(Ship ship, IntVector2 cell, ID<PartRules> id) =>
        ship.Parts[cell] is { } p && p.Rules.ID == id && p.Location == cell && p.Health > 0 ? p : null;

    /// <summary>The part on the live holder now, or null.</summary>
    internal override Part? StepPart(StepContext c) =>
        !Loose && PartCell is { } cell && c.Sim.Ships[HolderId] is { } holder ? PartAt(holder, cell, new ID<PartRules>(Def(c).Part.Value)) : null;

    /// <summary>
    /// Spec 1108: a part was salvaged (vanilla PartFlags.Salvaged when the last hit is salvage damage), on any ship, also a piece that broke
    /// off. The running recover step whose part it is drops its unit there. Runs in the sim, in the part's removal.
    /// </summary>
    internal static void PartSalvaged(Ship ship, Part part)
    {
        if (Run.Current is not { } run || ship.Sim is not { } sim || sim != run.Game.Sim) return;
        Vector2 at = ship.DetTransformPointToWorld(part.LocalCenter);
        // The part keeps its cell when the ship breaks apart; the place tells two parts apart.
        var match = ContentObjective.RunningSteps(run.Mode, run.Game)
            .Where(x => x.Run is RecoverRun r && !r.Loose && r.PartCell == part.Location && Def(x.Context).Part.Value == part.Rules.ID.ToString()
                && (r.LastPartLocation ?? at).DistanceTo(at) <= SplitDistance)
            .OrderBy(x => (((RecoverRun)x.Run).LastPartLocation ?? at).DistanceTo(at)).FirstOrDefault();
        if (match.Run is RecoverRun found) found.Drop(match.Context, at, 0f, $"salvaged from {ship.Metadata.PlainShipName}");
    }

    internal override void Lines(StepContext c, List<Objective.DisplayLine> lines) =>
        c.Mission.AddLine(c, lines, Loose && Def(c).LooseText is { } loose ? loose : c.Def.LineText, CompletionState.InProgress);

    internal override ObjectiveTargetShip? StepShip(StepContext c) => Loose ? null : new ObjectiveTargetShip(c.Game, c.Mission.NodeId, HolderId);

    /// <summary>The loose unit, else the part, else the holder (also in stasis), else the ship's place.</summary>
    internal override Vector2? Where(StepContext c) =>
        Loose ? LooseUnit(c)?.DetWorldLocation ?? LooseAt
            : LastPartLocation ?? new ObjectiveTargetShip(c.Game, c.Mission.NodeId, HolderId).DetLocation() ?? c.Mission.SpawnOf(Def(c).From).Location;

    internal override Circle? Area(StepContext c) => Where(c) is { } at ? new Circle(at, Loose ? LooseRadius : AreaRadius) : null;

    /// <summary>Spec 2292: the ship on radar, else its area marker, else its place (also in stasis).</summary>
    internal override FocusTarget? Focus(StepContext c) =>
        new(c.Mission.NodeId, Loose ? null : c.Sim.Ships[HolderId], Loose ? null : AreaMarkers(c).Select(id => (ObjectID?)id).FirstOrDefault(), Where(c));

    internal override IEnumerable<ResourceId> Cargo(StepContext c) => [Def(c).Item];

    /// <summary>Tests (ms_step): the unit drops at the first player ship, which takes it.</summary>
    internal override void Finish(StepContext c)
    {
        var ship = SimQueries.FirstHumanShip(c.Sim) ?? throw new InvalidOperationException("no human ship");
        if (!Loose) Drop(c, ship.DetWorldCenter, ship.DetWorldBoundingCircle.Radius, "test finish");
        TestHarness.RunCommand("ev_collect", Def(c).Item.Value);
    }

    /// <summary>Tests: "installed" (the part is on a live hull), "piece" (the part is on a junk piece of at most 4 parts), "loose".</summary>
    internal override double? Measure(StepContext c, string name) => name switch
    {
        "installed" => StepPart(c) is null ? 0 : 1,
        "piece" => StepPart(c) is not null && c.Sim.Ships[HolderId] is { IsJunk: true } piece && piece.Parts.Count <= 4 ? 1 : 0,
        "loose" => Loose ? 1 : 0,
        _ => null,
    };
}

/// <summary>Spec 1108: vanilla removes a part whose health ends, salvaged or destroyed, here. A salvaged mission part drops its unit.</summary>
[HarmonyLib.HarmonyPatch(typeof(PartsManager), "OnPartDestroyed")]
static class RecoverPartSalvagedPatch
{
    static void Postfix(PartsManager __instance, object? sender)
    {
        if (sender is not Part part || !part.Flags.HasFlag(PartFlags.Salvaged)) return;
        Errors.Guard("recover part salvaged", () => RecoverRun.PartSalvaged(__instance.Ship, part));
    }
}
