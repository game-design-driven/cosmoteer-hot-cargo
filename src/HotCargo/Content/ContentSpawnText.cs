using System.Globalization;
using System.Text;
using Cosmoteer;
using Halfling;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2610, 2624: writes a content spawn tree as vanilla rules text. The vanilla reader then reads it in memory, so every default and
/// range comes from vanilla.
/// </summary>
internal static class ContentSpawnText
{
    /// <summary>
    /// Spec 105: the system scale and the sun clearance, read once from mod/contracts/system_scale.rules. The rules text gets numbers, so
    /// it parses in memory with no file of its own (the file says that a change needs a game restart).
    /// </summary>
    static readonly Lazy<(float Scale, float SunClearance, float RouteSunClearance)> SystemScale = new(() =>
    {
        var file = new Halfling.ObjectText.OTFile(Path.Combine(Mod.ModRoot, "contracts", "system_scale.rules"));
        float Read(string name) => App.ObjectTextSerializer.ReadFromPath<float>(file, name);
        return (Read("Scale"), Read("SunClearance"), Read("RouteSunClearance"));
    });

    /// <summary>Spec 36, 105: a moving ship's route passes a sun at least this far from its center.</summary>
    internal static float RouteSunClearance => SystemScale.Value.RouteSunClearance;
    const string TierTables = "&<./Data/modes/career/tier_tables.rules>";

    /// <param name="tag">The spawn's own tag (spec 2617).</param>
    /// <param name="anyNebula">Tests only: the spawn ignores its nebula rules, so a system without nebulas can place it.</param>
    internal static string Write(Spawn spawn, Func<Spawn, string> tag, string indent, bool anyNebula = false) => Write(spawn, tag, indent, child: false, anyNebula);

    static string Write(Spawn spawn, Func<Spawn, string> tag, string indent, bool child, bool anyNebula)
    {
        var d = spawn.Required;
        // An existing object, a field and a miner come from C# when the offer spawns (ContentObjective.Spawner); they write no spawner.
        if (d is ExistingSpawn or FieldSpawn or MinerSpawn) return "";
        var sb = new StringBuilder();
        void Line(string s) => sb.Append(indent).Append('\t').Append(s).Append('\n');
        // A base inherits the vanilla military station spawner and changes its side, its tags and its placement.
        if (d is BaseSpawn) sb.Append(indent).Append(": <./Data/modes/career/sectors/sysgen_military_stations.rules>/BaseMilitaryStation\n");
        sb.Append(indent).Append("{\n");
        IEnumerable<string> ownTags = [];
        switch (d)
        {
            case GroupSpawn:
                Line("Type = None");
                break;
            case BaseSpawn:
                Line("Allegiance = Unique");
                Line("Features = [Landmark, HideUntilDiscovered]");
                ownTags = ["station", "military_station"];
                break;
            case MarkerSpawn m:
                Line("Type = Doodads");
                Line($"DoodadType = {m.Doodad.Value}");
                if (m.Size > 0) Line($"ScaleFactor = {Num(m.Size)}");
                if (m.Visibility is MarkerVisibility.FogOnly or MarkerVisibility.Hidden) Line("ShowOnlyInFog = true");
                if (m.Visibility is MarkerVisibility.Undiscovered or MarkerVisibility.Hidden) Line("Undiscovered = true");
                if (m.Visibility is MarkerVisibility.Undiscovered or MarkerVisibility.Hidden or MarkerVisibility.Unknown) Line("HideIfUnexplored = true");
                if (m.Visibility == MarkerVisibility.Unknown) Line("AutoRemoveWhenDiscovered = true");
                if (!Enum.IsDefined(m.Visibility)) throw new InvalidOperationException($"{spawn.Name}: unknown marker visibility {m.Visibility}");
                if (m.RemoveWith is { } with) Line($"AutoRemoveWhenTagDestroyed = {tag(with)}");
                break;
            case DoodadsSpawn ds:
                if (ds.Types.Count == 0 || ds.Types.Any(x => x.Weight < 1)) throw new InvalidOperationException($"{spawn.Name}: a doodads spawn needs types, each with a weight of 1 or more");
                Line("Type = Doodads");
                Line($"DoodadTypes [ {string.Join(" ", ds.Types.Select(x => $"{{ Type = {x.Type.Value}; ChanceWeight = {x.Weight}; }}"))} ]");
                break;
            case ShipsSpawn s:
                Line("Type = Ships");
                Line($"Allegiance = {s.Allegiance}");
                if (s.Design is { } design) Line($"Ship = {design.Value}");
                if (s.Criteria is { } c)
                {
                    var parts = new List<string>();
                    if ((c.Tiers is not null ? 1 : 0) + (c.AnyTier ? 1 : 0) + (c.TierOffset != 0 || c.FleetTier ? 1 : 0) > 1)
                        throw new InvalidOperationException($"{spawn.Name}: a ship pick has one tier rule: a fixed tier range, any tier, or the tier field with an offset");
                    if (c.Tiers is { } tiers) parts.Add($"Tier = [{tiers.Min.ToString(CultureInfo.InvariantCulture)}, {tiers.Max.ToString(CultureInfo.InvariantCulture)}]");
                    else if (!c.AnyTier) parts.Add("UseTierField = true");
                    if (c.LocalFaction) parts.Add("UseLocalFactionWeights = true");
                    if (c.TierOffset != 0) parts.Add($"Tier = {c.TierOffset.ToString(CultureInfo.InvariantCulture)}");
                    if (c.AllowTierRangeExpansion) parts.Add("AllowTierRangeExpansion = true");
                    if (c.Tags.Count > 0) parts.Add($"Tags = [{string.Join(", ", c.Tags.Select(t => t.Value))}]");
                    if (c.EvenTypes) parts.Add("UseEvenShipTypeDistribution = true");
                    if (c.FleetTier) parts.Add("FleetTierRemapTable = &<./Data/modes/career/fleet_tier_remap_table.rules>/FleetTierRemapTable");
                    Line("ShipCriteria { " + string.Join("; ", parts) + " }");
                }
                if (s.Design is null == s.Criteria is null) throw new InvalidOperationException($"{spawn.Name}: a ship spawn needs exactly one of Design and Criteria");
                if (s.Ai is { } ai)
                    Line($"AI {{ Type = {ai.Type.Value}; ChanceToConsiderSurrenderingToPlayer = {Num(ai.SurrenderChance)}"
                         + (ai.PatrolRadius is { } patrol ? $"; PatrolRadius = {Num(patrol)}" : "")
                         + (ai.AcquireRange is { } acquire ? $"; TargetAcquireRangeFromOrigin = {Num(acquire)}" : "")
                         + (ai.UnacquireRange is { } unacquire ? $"; TargetUnacquireRangeFromOrigin = {Num(unacquire)}" : "")
                         + (ai.Origin is { } origin ? $"; PatrolOriginTag = {{ Mode=Latest; Tag={tag(origin)}; }}" : "") + " }");
                if (s.Derelict is { } derelict)
                {
                    Line("SpawnCrew = false");
                    Line("InitToMax = false");
                    Line($"RandomHealthRange = [{Num(derelict.Min)}, {Num(derelict.Max)}]");
                }
                if (s.Derelict is not null || s.KeepsDamage) Line("RememberPhysicalState = true");
                if (s.Cargo is not null || s.KeepsCargo) Line("RememberResourcesAndCrew = true");
                if (s.Cargo is { } cargo)
                {
                    if (cargo.Min < 1 || cargo.Max < cargo.Min) throw new InvalidOperationException($"{spawn.Name}: the cargo needs 1 <= Min <= Max");
                    Line($"ResourceLoadout [ {{ ResourceType = {cargo.Resource.Value}; RandomWeight = 1; Quantity = [{cargo.Min}, {cargo.Max}]; }} ]");
                }
                if (s.Names.Count > 0) Line($"NameGenerator = {{ Type = NameList; Names = [{string.Join(", ", s.Names.Select(Quote))}]; }}");
                if (s.Labels.Count > 0) Line($"Labels = [{string.Join(", ", s.Labels.Select(Quote))}]");
                if (s.StandardFame)
                {
                    Line($"FamePerTier = {TierTables}/StandardFamePerTier");
                    Line($"MaxFamePerTier = {TierTables}/StandardMaxFamePerTier");
                }
                break;
            default:
                throw new InvalidOperationException($"{spawn.Name}: the spawn kind {d.GetType().Name} cannot be written as rules");
        }
        Line($"Tags = [{string.Join(", ", ownTags.Concat(d.Tags.Select(t => t.Value)).Prepend(tag(spawn)))}]");
        if (d.SameFaction) Line("SynchronizeFactions = true");
        if (d.SameAllegiance) Line("SynchronizeAllegiance = true");
        if (d.Anchor == Anchor.Tag)
        {
            Line("RootLocation = Tag");
            Line($"RootLocationTag = {(d.AnchorTag ?? throw new InvalidOperationException($"{spawn.Name}: Anchor.Tag needs an AnchorTag")).Value}");
        }
        // Anchor.Fleet: the code that runs the spawn gives the root location (ContentObjective.SpawnNow).
        else if (d.Anchor == Anchor.Fleet && child) throw new InvalidOperationException($"{spawn.Name}: a child spawn places from its parent or a tag, not from the fleet");
        Line($"Distance = [{Dist(d.Distance)}, {Dist(d.DistanceMax.Value > 0 || d.DistanceMax.Kind == DistKind.Tuned ? d.DistanceMax : d.Distance)}]");
        Line(d.CountMax > d.Count ? $"Count = [{d.Count}, {d.CountMax}]" : $"Count = {d.Count}");
        if (d.Chance is { } chance) Line($"SpawnChance = {Num(chance)}");
        string Of(TagOrSpawn p) => p.Tag?.Value ?? tag(p.Spawn ?? throw new InvalidOperationException($"{spawn.Name}: a place with no tag and no spawn"));
        // A base has vanilla distance rules of its own; content replaces them, also with none.
        if (d.AwayFrom.Count > 0 || d is BaseSpawn) Line($"MinDistanceFromTags = [{string.Join(", ", d.AwayFrom.Select(a => $"[{Of(a.Of)}, {Dist(a.Distance)}]"))}]");
        if (d.NearTo.Count > 0) Line($"MaxDistanceFromTags = [{string.Join(", ", d.NearTo.Select(a => $"[{Of(a.Of)}, {Dist(a.Distance)}]"))}]");
        if (d.AwayFromNebulas.Count > 0) Line($"MinDistanceFromNebulas = [{string.Join(", ", d.AwayFromNebulas.Select(a => $"[{a.Nebula.Value}, {Dist(a.Distance)}]"))}]");
        // Vanilla checks MaxDistanceFromNebulas as an OR: inside any one of the types counts.
        if (d.InNebulas.Count > 0 && !anyNebula) Line($"MaxDistanceFromNebulas = [{string.Join(", ", d.InNebulas.Select(n => $"[{n.Value}, 0]"))}]");
        if (d.SiblingGap.Value > 0) Line($"MinDistanceFromSiblings = {Dist(d.SiblingGap)}");
        Line("SuppressLocationAssertions = true");
        if (d.Children.Count > 0)
        {
            Line("SubSpawners");
            Line("[");
            foreach (var c in d.Children) sb.Append(Write(c, tag, indent + "\t\t", child: true, anyNebula));
            Line("]");
        }
        sb.Append(indent).Append("}\n");
        return sb.ToString();
    }

    /// <summary>A distance as a rules value: a number, or an expression of the system scale (spec 105).</summary>
    internal static string Dist(Dist d) => Num(Value(d));

    /// <summary>Spec 105: a distance in world units, with the system scale of its kind.</summary>
    internal static float Value(Dist d) => d.Kind switch
    {
        DistKind.Fixed => d.Value,
        DistKind.Scaled => SystemScale.Value.Scale * d.Value,
        DistKind.SunGap => Math.Max(SystemScale.Value.Scale * d.Value, SystemScale.Value.SunClearance),
        DistKind.Tuned => (d.Selector ?? throw new InvalidOperationException("a tuned distance without its tunable"))(new Tunables()),
        _ => throw new ArgumentOutOfRangeException(nameof(d), d.Kind, null),
    };

    internal static string Num(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
