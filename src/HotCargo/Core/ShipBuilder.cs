using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Paint;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Random;

namespace HotCargo.Core;

/// <summary>
/// Ships that Hot Cargo designs from vanilla parts (the scavenger, the thieves, the Mining Escort miner): build a design from a part
/// list, save it, and spawn full ships of it. Rotation 0 faces up (-y); a part's cell is the top left of its rotated footprint.
/// </summary>
internal static class ShipBuilder
{
    /// <summary>
    /// Spec 1973: the vanilla blueprint add (also the physical part), for a part that the game itself places on a ship (the Prototype
    /// Core, a breach). Vanilla refuses a part that is not buildable (IsBuildable = false: PartNotBuildable) while no such part exists yet.
    /// When that is the only reason, the part goes on with force: every other check (overlap, borders, blocked) has passed.
    /// </summary>
    internal static bool TryAddPlacedPart(ShipUpdateInfo sui, PartRules rules, IntVector2 cell, int rot, bool flipX, bool allowOverwrite, bool addDoors,
        out Cosmoteer.Ships.Blueprints.InvalidReasons reasons)
    {
        if (sui.TryAddBlueprintPart(rules, cell, rot, flipX, mirrorPhysical: true, allowOverwrite, addDoors, hireCrew: false, out reasons)) return true;
        if (rules.IsBuildable || reasons != Cosmoteer.Ships.Blueprints.InvalidReasons.PartNotBuildable) return false;
        return sui.TryAddBlueprintPart(rules, cell, rot, flipX, mirrorPhysical: true, allowOverwrite: true, addDoors, hireCrew: false, out reasons, force: true);
    }

    internal readonly record struct PartAt(string Part, int X, int Y, int Rot);

    /// <summary>A vanilla roof decal in tile coordinates. Layer 0 to 2 takes decal color 1 to 3 of the ship's paint.</summary>
    internal readonly record struct DecalAt(int Layer, string Decal, int X, int Y, int W, int H);

    /// <summary>
    /// Paints the decals on the roof. The headless sim (tests, CI) loads no decal textures, so it has no decal catalog; decals are only
    /// looks, so there the design goes without them.
    /// </summary>
    internal static void AddDecals(Ship ship, IEnumerable<DecalAt> decals)
    {
        if (ship.Rules.Roofs.RoofDecals.Count == 0) return;
        foreach (var (layer, decal, x, y, w, h) in decals)
            ship.DecalLayers[layer].AddDecal(new Decal(new ID<Decal>(decal), new IntVector2(x, y), new IntVector2(w, h), 0, flipX: false, invert: false));
    }

    /// <summary>The ship rules that hold every part of the layout (the terran rules in 0.30.5a), found from the rules, not named.</summary>
    internal static ShipRules RulesFor(IEnumerable<PartAt> layout, string what)
    {
        var ids = layout.Select(p => new ID<PartRules>(p.Part)).Distinct().ToList();
        return GameApp.Rules.Ships.FirstOrDefault(r => !r.IsAsteroid && ids.All(r.PartsByID.ContainsKey))
            ?? throw new InvalidOperationException($"{what} design: no ship rules hold all its parts");
    }

    /// <summary>Builds a design from a layout, in the given rules. Throws when a part does not fit, so a rules change shows at once.</summary>
    internal static Ship Build(ShipRules rules, IEnumerable<PartAt> layout, string name, string what)
    {
        var ship = new Ship(rules, name, 0, randSeed: 1UL);
        // One update per part: the automatic door rule adds doors only toward parts that the ship already has.
        foreach (var (part, x, y, rot) in layout)
        {
            using var sui = ShipUpdateInfo.Alloc(ship);
            var partRules = rules.PartsByID[new ID<PartRules>(part)];
            if (!sui.TryAddBlueprintPart(partRules, new IntVector2(x, y), rot, flipX: false, mirrorPhysical: false, allowOverwrite: false, addDoors: true,
                    hireCrew: false, out var reasons, force: false))
                throw new InvalidOperationException($"{what} design: cannot add {part} at {x},{y} rot {rot}: {reasons}");
            sui.Apply();
        }
        ship.MatchPhysicalToBlueprints();
        return ship;
    }

    /// <summary>
    /// The saved design of a layout, in the rules that hold its parts. <paramref name="decorate"/> can paint the design before it is saved.
    /// Throws when the design fails the ship editor checks (<see cref="ShipCheck"/>), so a layout change that cuts a crew path shows at once.
    /// </summary>
    internal static byte[] DesignBytes(IReadOnlyList<PartAt> layout, string name, string what, Action<Ship>? decorate = null)
    {
        using var ship = Build(RulesFor(layout, what), layout, name, what);
        ShipCheck.Require(ship, $"{what} design {name}");
        decorate?.Invoke(ship);
        using var stream = new MemoryStream();
        ship.SaveDesign(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// A full ship of a saved design with crew, power and empty storage bays, at the spot, facing the direction, not yet in the sim. The object
    /// ID and the random seed come from the given random source (sim.Rand in a tick, the spawner's rand in system generation), so every co-op
    /// machine builds the same ship. The caller sets the AI and adds the ship.
    /// </summary>
    internal static Ship Load(SimRoot sim, Rand rand, byte[] design, string name, int playerIndex, Vector2 at, Direction facing)
    {
        ObjectID id;
        do id = ObjectID.NewRandom(rand); while (!sim.IsObjectIDAvailable(id));
        ulong seed = rand.UInt64();
        var ship = Ship.Load(design, name, playerIndex, spawnWithCrew: true, initializeToMax: true, randSeed: seed, id: id);
        ship.WorldCenter = at;
        ship.WorldRotation = facing - (float)ship.FlightDirection;
        return ship;
    }
}
