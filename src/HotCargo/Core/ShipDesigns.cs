using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Factions;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Paint;
using Halfling;
using Halfling.ObjectText;
using HarmonyLib;
using PartAt = HotCargo.Core.ShipBuilder.PartAt;

namespace HotCargo.Core;

/// <summary>
/// Spec 2600 to 2606: the ships that Hot Cargo designs (ShipBuilder layouts) are vanilla built-in ships. Areas add their designs in
/// Register. When the game has loaded its rules, each design goes into the built-in ship database: once, or once for each faction with
/// a civilian trade ship (in that faction's paint). Content then names a design like a vanilla ship: <c>Ship = hc_escape_pod</c>, or
/// <c>ShipCriteria { Tags = [hc_escape_pod] }</c> for the local faction's copy, and the vanilla spawners apply their own rules
/// (allegiance, crew, health, AI, stasis, tier). A design carries only its own tag, so vanilla spawners never pick it by themselves.
/// </summary>
internal static class ShipDesigns
{
    /// <param name="Name">The ship name: the name of its ship file, which the game shows.</param>
    /// <param name="Id">The built-in ID. With PerFaction, the ID of a copy is Id + "_" + the faction ID.</param>
    /// <param name="Tag">The built-in tag. Designs can share one (the thief of each tier).</param>
    /// <param name="Layout">The parts.</param>
    /// <param name="PerFaction">One copy for each faction with a civilian trade ship, in that ship's paint. Needed for the
    /// FactionCivilian and FactionMilitary allegiances, which take the faction of the built-in ship.</param>
    /// <param name="Decorate">Paints the design before it is saved (decals).</param>
    internal sealed record Design(string Name, string Id, string Tag, IReadOnlyList<PartAt> Layout, bool PerFaction, Action<Ship>? Decorate = null);

    static readonly List<Func<IEnumerable<Design>>> Sources = [];

    /// <summary>The designs, from every source, in the order that the areas added them. Throws on an ID that comes twice.</summary>
    internal static List<Design> All()
    {
        var all = Sources.SelectMany(source => source()).ToList();
        foreach (var d in all)
            if (!d.Id.StartsWith("hc_", StringComparison.Ordinal) || !d.Tag.StartsWith("hc_", StringComparison.Ordinal))
                throw new InvalidOperationException($"ship design {d.Id}: the ID and the tag ({d.Tag}) must start with hc_, so no vanilla tag picks it");
        if (all.GroupBy(d => d.Id).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidOperationException($"ship design {twice.Key} comes twice");
        return all;
    }

    /// <summary>Adds a source of designs. Areas call it in Register; the source runs after the rules load, so it can read them.</summary>
    internal static void Add(Func<IEnumerable<Design>> source) => Sources.Add(source);

    /// <summary>The folder for the ship files, in the mod's own C# folder, where the log and the tunables defaults are.</summary>
    static string Folder => Path.Combine(Mod.ModRoot, "csharp", "designs");

    static readonly ID<BuiltinShipTag> TradeTag = new("trade");
    static readonly Dictionary<ID<FactionRules>, PaintScheme?> Paints = new();

    /// <summary>
    /// Spec 1869, 2601: the paint of a faction's civilian ships: the paint scheme of its trade built-in ship with the lowest ID. Null when the
    /// faction has none.
    /// </summary>
    internal static PaintScheme? FactionPaint(ID<FactionRules> faction)
    {
        if (Paints.TryGetValue(faction, out var cached)) return cached;
        var source = GameApp.Rules.BuiltinShips.Where(b => b.Faction == faction && b.Tags?.Contains(TradeTag) == true)
            .OrderBy(b => b.ID.ToString(), StringComparer.Ordinal).FirstOrDefault();
        PaintScheme? paint = null;
        if (source is not null)
        {
            using var ship = source.File.LoadShipBlueprints();
            paint = ship.Metadata.GetPaintScheme();
        }
        return Paints[faction] = paint;
    }

    /// <summary>Factions with a civilian trade built-in ship, by ID: the factions that get a copy of a PerFaction design.</summary>
    static List<ID<FactionRules>> PaintedFactions() =>
        [.. GameApp.Rules.BuiltinShips.Where(b => b.Tags?.Contains(TradeTag) == true).Select(b => b.Faction).OfType<ID<FactionRules>>()
            .Distinct().OrderBy(f => f.ToString(), StringComparer.Ordinal)];

    /// <summary>
    /// Spec 2600, 2601: writes a ship file for each design (and faction copy) and adds it to the built-in ship database. The entries come from
    /// a rules file next to the ship files, through the vanilla reader, which checks that each file exists. Every machine builds the same
    /// files from the same rules, so co-op games and the rules hash match.
    /// </summary>
    internal static void Publish()
    {
        var db = GameApp.Rules.BuiltinShips;
        if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true);
        var entries = new List<string>();
        var designs = All();
        foreach (var d in designs)
        {
            var layout = d.Layout;
            int tier = Tier(layout, d.Id);
            foreach (var faction in d.PerFaction ? PaintedFactions().Select(f => (ID<FactionRules>?)f) : [null])
            {
                string id = faction is { } fid ? $"{d.Id}_{fid}" : d.Id;
                // Vanilla takes the ship name from a file name that ends in .ship.png (Ship.GetNameFromFilename). The content is the plain design
                // stream (Ship.SaveDesign, no picture): Ship.Load reads it by its header, so no renderer is needed.
                string file = Path.Combine(Folder, id, d.Name + ".ship.png");
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                var paint = faction is { } f ? FactionPaint(f) : null;
                File.WriteAllBytes(file, ShipBuilder.DesignBytes(layout, d.Name, d.Id, ship =>
                {
                    if (paint is not null) ship.Metadata.SetPaintScheme(paint);
                    d.Decorate?.Invoke(ship);
                }));
                entries.Add($"\t{{ File = \"{id}/{d.Name}.ship.png\"; ID = \"{id}\"; Tier = {tier.ToString(CultureInfo.InvariantCulture)}; Tags = [{d.Tag}]"
                            + (faction is { } fac ? $"; Faction = {fac}" : "") + " }");
            }
        }
        string rules = Path.Combine(Folder, "ships.rules");
        File.WriteAllText(rules, "Ships\n[\n" + string.Join("\n", entries) + "\n]\n");
        var ships = App.ObjectTextSerializer.ReadFromPath<List<BuiltinShipRules>>(new OTFile(rules), "Ships")
            ?? throw new InvalidDataException($"{rules}: no Ships list");
        foreach (var b in ships)
        {
            if (!db._shipsByID.TryAdd(b.ID, b)) throw new InvalidDataException($"built-in ship {b.ID} exists already");
            db._ships.Add(b);
        }
        Log.Info($"ship designs: {ships.Count} built-in ships from {designs.Count} designs ({string.Join(", ", designs.Select(d => d.Id))})");
    }

    /// <summary>Spec 2600: the built-in tier of a design: the first vanilla tier whose value maximum covers the vanilla cost of its parts.</summary>
    static int Tier(IReadOnlyList<PartAt> layout, string what)
    {
        using var ship = ShipBuilder.Build(ShipBuilder.RulesFor(layout, what), layout, what, what);
        int value = ship.Parts.TotalMoneyValue;
        return Enumerable.Range(1, GameData.TierCount).FirstOrDefault(t => value <= GameData.TierValueMaximum(t), GameData.TierCount);
    }

    /// <summary>
    /// Spec 2602: the ship references of rules text that name no built-in ship: a <c>Ship</c> or <c>Ships</c> ID of a ship spawner
    /// (<c>Type = Ships</c>), and a <c>ShipCriteria</c> tag that no built-in ship carries. One line each, with the file and the node.
    /// </summary>
    internal static List<string> Problems(OTFile file, string where)
    {
        var db = GameApp.Rules.BuiltinShips;
        var tags = db.SelectMany(b => b.Tags ?? []).ToHashSet();
        var problems = new List<string>();
        void Walk(OTNode node, string path)
        {
            if (node is not OTParentNode parent) return;
            if (parent is OTGroupNode g)
            {
                if (Field(g, "Type") == "Ships")
                {
                    foreach (var id in ShipIds(g)) if (!db.HasShip(new ID<BuiltinShipRules>(id))) problems.Add($"{where} {path}: no built-in ship '{id}'");
                }
                if (g.LocalChildren.Contains("ShipCriteria") && g.LocalChildren["ShipCriteria"] is OTGroupNode criteria && criteria.LocalChildren.Contains("Tags")
                    && criteria.LocalChildren["Tags"] is OTListNode list)
                    foreach (var tag in list.LocalChildren.OfType<OTFieldNode>().Select(t => t.Value))
                        if (!tags.Contains(new ID<BuiltinShipTag>(tag))) problems.Add($"{where} {path}: no built-in ship has the tag '{tag}'");
            }
            int i = 0;
            foreach (var child in parent.LocalChildren.OfType<OTNode>()) Walk(child, $"{path}/{(child.Name.Length > 0 ? child.Name : (i++).ToString(CultureInfo.InvariantCulture))}");
        }
        Walk(file, "");
        return problems;
    }

    static string? Field(OTGroupNode g, string name) => g.LocalChildren.Contains(name) && g.LocalChildren[name] is OTFieldNode f ? f.Value : null;

    /// <summary>The IDs of a ship spawner's Ship or Ships: a plain ID, or a group with ShipID.</summary>
    static IEnumerable<string> ShipIds(OTGroupNode spawner)
    {
        if (spawner.LocalChildren.Contains("Ship") && Id(spawner.LocalChildren["Ship"]) is { } one) yield return one;
        if (spawner.LocalChildren.Contains("Ships") && spawner.LocalChildren["Ships"] is OTListNode list)
            foreach (var item in list.LocalChildren) if (Id(item) is { } id) yield return id;
    }

    static string? Id(object node) => node switch
    {
        OTFieldNode f => f.Value,
        OTGroupNode g => Field(g, "ShipID"),
        _ => null,
    };

    /// <summary>Spec 2602: checks every rules file of the mod and reports each problem in the log and the error overlay.</summary>
    internal static void CheckContent()
    {
        // determinism: a load check; it only reports, and the files are sorted.
        var problems = Directory.EnumerateFiles(Mod.ModRoot, "*.rules", SearchOption.AllDirectories)
            .Where(p => !p.StartsWith(Folder, StringComparison.Ordinal)).Order(StringComparer.Ordinal)
            .SelectMany(p => Problems(new OTFile(p), Path.GetRelativePath(Mod.ModRoot, p))).ToList();
        foreach (var p in problems) Errors.Report("ship designs", p);
        Log.Info($"ship designs: content check, {problems.Count} problems");
    }

    /// <summary>After the game applies the mods to its rules, and before anything reads the rules hash.</summary>
    [HarmonyPatch(typeof(Assets), nameof(Assets.ApplyPostLoadMods))]
    static class AfterRulesPatch
    {
        static void Postfix()
        {
            try { Publish(); }
            catch (Exception ex) { Errors.Report("ship designs", $"publishing the mod's ship designs failed: {ex.Message}", ex); return; }
            try { CheckContent(); }
            catch (Exception ex) { Errors.Report("ship designs", $"the content check failed: {ex.Message}", ex); }
        }
    }
}
