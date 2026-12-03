using Cosmoteer;
using Cosmoteer.Ships;
using HotCargo.Core;

namespace HotCargo.Dev;

/// <summary>
/// Autotest command shipcheck_all: runs the ship editor checks (<see cref="ShipCheck"/>) over every ship design that Hot Cargo makes or
/// changes: the built designs as published built-in ships (ShipDesigns: every faction copy, every thief tier), the career starter presets in mod/tech/starters, and each
/// vanilla starter after Fit Tech Vaults and with the Prototype Core on its hull. It works on the main menu. One log line per ship; field ship_failures counts the ships with problems.
/// </summary>
static class ShipCheckAutotest
{
    static int _failures = -1;

    internal static void Register()
    {
        Autotest.Commands["shipcheck_all"] = _ =>
        {
            _failures = 0;
            foreach (var (name, load) in Designs())
            {
                string result;
                try
                {
                    using var ship = load();
                    var problems = ShipCheck.Problems(ship);
                    result = problems.Count == 0 ? "ok" : $"FAIL {string.Join("; ", problems)}";
                }
                catch (Exception ex) { result = $"FAIL {ex.Message}"; }
                if (result != "ok") _failures++;
                Log.Info($"AUTOTEST shipcheck {name}: {result}");
            }
        };
        Autotest.Fields["ship_failures"] = () => _failures;
        // Spec 2602: designs_check <rules text>: the load check of ship references (ShipDesigns.Problems) on this text. Field
        // designs_problems: the problems it found; each one is a log line.
        Autotest.Commands["designs_check"] = arg =>
        {
            var problems = ShipDesigns.Problems(new Halfling.ObjectText.OTFile(new StringReader(arg)), "test");
            foreach (var p in problems) Log.Info($"AUTOTEST designs_check: {p}");
            _designProblems = problems.Count;
        };
        Autotest.Fields["designs_problems"] = () => _designProblems;
        // Spec 2600: design_track <tag>: field design_live counts the live ships whose blueprints are a published design with that tag.
        Autotest.Commands["design_track"] = arg => _designTag = new Cosmoteer.Data.ID<Cosmoteer.Data.BuiltinShipTag>(arg.Trim());
        // design_lineup <faction> <tag> <tag> ...: test only (screenshots). For each tag, the faction's built-in ship with it (the lowest tier,
        // then the lowest ID) spawns through the vanilla spawner, neutral and facing up, in a row 1,500 from the fleet; the camera shows the row.
        Autotest.Commands["design_lineup"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var faction = new Cosmoteer.Data.ID<Cosmoteer.Factions.FactionRules>(p[0]);
            var sim = Autotest.RequireRun().Game.Sim;
            var start = Autotest.ClearSpotNear(sim, SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ships"), 1500f, 400f);
            float x = start.X;
            foreach (var tag in p.Skip(1).Select(t => new Cosmoteer.Data.ID<Cosmoteer.Data.BuiltinShipTag>(t)))
            {
                var b = GameApp.Rules.BuiltinShips.Where(b => b.Faction == faction && b.Tags?.Contains(tag) == true)
                    .OrderBy(b => b.SpawnTier ?? b.Tier).ThenBy(b => b.ID.ToString(), StringComparer.Ordinal).FirstOrDefault()
                    ?? throw new InvalidOperationException($"no built-in ship of {faction} with the tag {tag}");
                var spawner = new Cosmoteer.Simulation.Stasis.StasisShipSpawner(sim, b.ID, new Halfling.Geometry.Vector2(x, start.Y), Cosmoteer.Generators.Simulation.SpawnedShipFeatures.None, 11UL) { ObjectAllegiance = -1 };
                spawner.Spawn(sim);
                var ship = sim.Ships[spawner.ReservedObjectID] ?? throw new InvalidOperationException($"{b.ID} did not spawn");
                ship.WorldRotation = Halfling.Geometry.Direction.Up - (float)ship.FlightDirection;
                ship.WorldCenter = new Halfling.Geometry.Vector2(x + ship.WorldBoundingRadius, start.Y);
                x += 2f * ship.WorldBoundingRadius + 30f;
                Log.Info($"AUTOTEST design_lineup {b.ID} tier {b.Tier} parts {ship.Parts.Count} radius {ship.WorldBoundingRadius:0}");
            }
            Autotest.Commands["camera"](string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{(start.X + x) / 2f} {start.Y} {x - start.X + 60f}"));
        };
        Autotest.Fields["design_live"] = () =>
        {
            var tag = _designTag ?? throw new InvalidOperationException("design_track first");
            var designs = GameApp.Rules.BuiltinShips.Where(b => b.Tags?.Contains(tag) == true).Select(b =>
            {
                using var ship = b.File.LoadShipBlueprints();
                return Parts(ship);
            }).ToList();
            if (designs.Count == 0) throw new InvalidOperationException($"no built-in ship has the tag {tag}");
            return Autotest.RequireRun().Game.Sim.Ships.Count(s => designs.Any(d => d.SetEquals(Parts(s))));
        };
    }

    static int _designProblems = -1;
    static Cosmoteer.Data.ID<Cosmoteer.Data.BuiltinShipTag>? _designTag;

    static HashSet<(string, Halfling.Geometry.IntVector2, int)> Parts(Ship ship) =>
        ship.BlueprintParts.Select(p => (p.Rules.ID.ToString(), p.Location, p.Rotation)).ToHashSet();

    static IEnumerable<(string Name, Func<Ship> Load)> Designs()
    {
        // Spec 2600: every design that Hot Cargo builds, as the built-in ship file that spawns (ShipDesigns).
        foreach (var b in GameApp.Rules.BuiltinShips.Where(b => b.ID.ToString().StartsWith("hc_", StringComparison.Ordinal)).OrderBy(b => b.ID.ToString(), StringComparer.Ordinal))
            yield return ($"design {b.ID}", () => b.File.LoadShipBlueprints());
        var starters = GameApp.Rules.CareerMode.StarterShips;
        int units = Tech.NewGameCheck.RequiredUnits(coop: false);
        for (int i = 0; i < starters.Length; i++)
        {
            var preset = starters[i].Ship;
            yield return ($"preset {preset.FilePath}", () => preset.LoadShipBlueprints());
            string vanilla = Tech.VaultDesigns.VanillaStarter(i);
            yield return ($"fitted {Path.GetFileName(vanilla)}", () => Tech.FitVaults.FitShip(vanilla, units, out _));
            yield return ($"prototype core on {Path.GetFileName(vanilla)}", () => WithPrototypeCore(vanilla));
        }
    }

    /// <summary>A vanilla design with the Prototype Core put on its hull like a carrier's (RecoverRun.Install). It must add no problem.</summary>
    static Ship WithPrototypeCore(string file)
    {
        var ship = Ship.Load(file, blueprintsOnly: true);
        try
        {
            var before = ShipCheck.Problems(ship);
            Content.RecoverRun.PutPart(ship, Content.Game.Part("yarden_zamir.prototype_core"));
            ShipCheck.RequireNoNew(ship, before, "the prototype core");
            return ship;
        }
        catch { ship.Dispose(); throw; }
    }

}
