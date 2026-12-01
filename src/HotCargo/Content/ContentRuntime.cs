using System.Globalization;
using System.Runtime.Loader;
using System.Text;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Cosmoteer.Mods;
using Cosmoteer.Simulation;
using Halfling;
using Halfling.Geometry;
using Halfling.ObjectText;
using Halfling.Random;
using HarmonyLib;
using HotCargo.Core;
using VanillaMission = Cosmoteer.Modes.Career.Missions.Mission;

namespace HotCargo.Content;

/// <summary>
/// Spec 2610, 2652: loads the content of every enabled mod after the rules load, checks it, and binds its missions: a metatype each
/// (spec 2619), and a vanilla spawner tree read from generated rules text, so the vanilla reader fills every default (spec 2610).
/// </summary>
internal static class ContentRuntime
{
    /// <summary>A pay effect of a track: the step whose end leads to it, and the first roll on the way (null: the step pays directly).</summary>
    internal sealed record PayPlan(PayEffect Effect, Step Step, Roll? FirstRoll);

    /// <summary>A track: the steps that one content objective runs (spec 2633), and its pay effects in a fixed order.</summary>
    internal sealed record TrackPlan(IReadOnlyList<Step> Steps, IReadOnlyList<PayPlan> Pays);

    /// <summary>A bound content mission: its definition, its objective tree, and its tracks.</summary>
    internal sealed class MissionPlan(Mission handle, string mod, string metatype, string hash)
    {
        public Mission Handle { get; } = handle;
        public MissionDef Definition { get; } = handle.Required;
        public string Mod { get; } = mod;
        public string Metatype { get; } = metatype;
        /// <summary>
        /// Spec 2672: changes when the mission's content changes. Limit: the hash of the mod's content files, so any content change of the
        /// mod fails its missions in progress after a reload or a restart. Revisit when players keep long saves across content updates.
        /// </summary>
        public string Hash { get; } = hash;
        /// <summary>The spawns of the offer and all their children.</summary>
        public IReadOnlyList<Spawn> OfferSpawns { get; } = [.. StepTree.WithChildren(handle.Required.Spawns)];
        public StepTree Tree { get; } = new(handle.Required.Steps, StepTree.WithChildren(handle.Required.Spawns));
        /// <summary>Offer spawns that can be missing: a spawn with a chance and everything below it.</summary>
        public IReadOnlySet<Spawn> OptionalSpawns { get; } =
            StepTree.WithChildren(handle.Required.Spawns).Where(s => s.Required.Chance is not null).SelectMany(s => StepTree.WithChildren([s])).ToHashSet();
        public IReadOnlyList<TrackPlan> Tracks { get; set; } = [];
        /// <summary>Spec 2627: true when the pay waits at a station (the last step is CollectPay); false when it pays at the site.</summary>
        public bool PaysAtStation { get; } = handle.Required.Steps.Count > 0 && handle.Required.Steps[^1].Definition is CollectPayStep;
        public SimulationGenerator? Generator { get; set; }

        /// <summary>The spawner tag of an offer spawn (spec 2617). Searched once, in the batch that spawns it; then the state holds the object.</summary>
    }

    static readonly Dictionary<string, MissionPlan> Plans = new(StringComparer.Ordinal);
    static readonly Dictionary<Spawn, SimulationGenerator> Generators = [];
    /// <summary>Spec 2617: the spawner tag of each content spawn. A mod's own spawn tags are short; another mod's carry its ID.</summary>
    static readonly Dictionary<Spawn, string> SpawnTags = [];
    /// <summary>A reward spawner for each pay definition and fame factor: the factor is a tunable, so one pay can need more than one.</summary>
    static readonly Dictionary<(PayDef, float), RewardSpawner> RewardSpawners = [];

    /// <summary>Spec 2674: one row for each mod with content, for the telemetry event content.loaded.</summary>
    internal sealed record ModLoad(string Mod, int Files, long CompileMs, bool Cached, int Missions, int Warnings, int Errors);
    internal static readonly List<ModLoad> Loads = [];

    /// <summary>Every content problem of the last load, for the log, the overlay and the tests.</summary>
    internal static readonly List<string> Problems = [];
    /// <summary>Spec 2657: the content hash that the rules hash mixes in.</summary>
    internal static ulong Hash { get; private set; }
    internal static IReadOnlyCollection<MissionPlan> All => Plans.Values;

    internal static MissionPlan? TryPlan(string fullId) => Plans.GetValueOrDefault(fullId);

    internal static MissionPlan Plan(string fullId) =>
        TryPlan(fullId) ?? throw new InvalidOperationException($"no content mission '{fullId}' is loaded");

    static readonly Tunables Defaults = new();

    internal static Tunables TunablesFor(GameRoot game) => Run.Current is { } run && run.Game == game ? run.T : Defaults;

    static string ModFolder => Path.Combine(Mod.ModRoot, "csharp", "content");

    /// <summary>Spec 2652: compiles, checks and binds the content of every enabled mod, in mod list order.</summary>
    internal static void LoadAll()
    {
        Plans.Clear();
        Generators.Clear();
        SpawnTags.Clear();
        RewardSpawners.Clear();
        Problems.Clear();
        Loads.Clear();
        var hash = new StringBuilder();
        hash.Append(ContentApi.Major).Append('.').Append(ContentApi.Minor);
        string gameIds = GameIdsSource();
        Directory.CreateDirectory(Path.Combine(Mod.ModRoot, "content-sdk"));
        File.WriteAllText(Path.Combine(Mod.ModRoot, "content-sdk", ContentCompiler.GameIdsPath), gameIds);

        var pages = new List<Events.EventRules>();
        var chains = new List<Chains.ChainRules>();
        var refs = ContentCompiler.References([typeof(ContentRuntime).Assembly.Location, typeof(GameApp).Assembly.Location, typeof(App).Assembly.Location]);
        var mods = ModInfo.LoadMods(loadActions: false, enabledOnly: true, autoDisable: false, out _);
        foreach (var mod in mods)
        {
            string folder = mod.Folder.ToString();
            string contentDir = Path.Combine(folder, "content");
            if (!Directory.Exists(contentDir)) continue;
            bool own = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) == Path.GetFullPath(Mod.ModRoot).TrimEnd(Path.DirectorySeparatorChar);
            // determinism: load code; the files are sorted.
            var files = Directory.EnumerateFiles(contentDir, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
                .Select(p => new ContentCompiler.Source(Path.GetRelativePath(contentDir, p), File.ReadAllText(p))).ToList();
            if (files.Count == 0) continue;
            var sw = System.Diagnostics.Stopwatch.StartNew(); // determinism: load timing for the log only.
            var result = Compile(mod.ID, files, gameIds, refs, out bool cached);
            hash.Append('|').Append(mod.ID).Append('=').Append(result.Hash);
            if (result.Image is null)
            {
                Report(mod.ID, own, result.Problems.Select(p => $"error {p.File}:{p.Line}: {p.Message}"));
                Loads.Add(new ModLoad(mod.ID, files.Count, sw.ElapsedMilliseconds, cached, 0, 0, result.Problems.Count));
                continue;
            }
            var assembly = new AssemblyLoadContext($"content {mod.ID}", isCollectible: true).LoadFromStream(new MemoryStream(result.Image));
            var loaded = ContentLoader.Load(mod.ID, assembly);
            var problems = loaded.Problems.Select(p => $"error {p}").Concat(ContentChecks.Check(loaded.Handles).Select(p => p.Line)).ToList();
            int warnings = problems.Count(p => p.StartsWith("warning", StringComparison.Ordinal));
            Report(mod.ID, own, problems);
            if (warnings < problems.Count)
            {
                Loads.Add(new ModLoad(mod.ID, files.Count, sw.ElapsedMilliseconds, cached, 0, warnings, problems.Count - warnings));
                continue;
            }
            Loads.Add(new ModLoad(mod.ID, files.Count, sw.ElapsedMilliseconds, cached, loaded.Handles.OfType<Mission>().Count(), warnings, 0));
            pages.AddRange(loaded.Handles.OfType<Page>().Where(h => h.Definition is not null).Select(h => ContentPages.Page(h, own)));
            chains.AddRange(loaded.Handles.OfType<Chain>().Where(h => h.Definition is not null).Select(h => ContentPages.Chain(h, own)));
            foreach (var s in loaded.Handles.OfType<Spawn>()) SpawnTags[s] = ContentRuntimeModel.MetatypeId(mod.ID, s.Id!, own);
            foreach (var m in loaded.Handles.OfType<Mission>())
                Plans[m.FullId!] = new MissionPlan(m, mod.ID, ContentRuntimeModel.MetatypeId(mod.ID, m.Id!, own), result.Hash);
            Log.Info($"content {mod.ID}: {files.Count} files, {loaded.Stories.Count} stories, {loaded.Handles.Count} handles, {sw.ElapsedMilliseconds} ms{(cached ? " (cached)" : "")}");
        }
        Hash = ContentRuntimeModel.StableHash(hash.ToString());
        Events.EventLibrary.FromContent = pages;
        Chains.ChainLibrary.FromContent = chains;
        foreach (var plan in Plans.Values) Bind(plan);
        Log.Info($"content: {Plans.Count} missions bound, hash {Hash:x16}, {Problems.Count} problems");
    }

    /// <summary>
    /// Spec 2654, 2667: compiles, loads, checks and binds a content folder against the loaded rules, and keeps nothing: no plan, no
    /// metatype, no page. The binding writes the rules text of each mission and outcome spawn to the check folder and reads it with the
    /// vanilla reader, so a bad rules value is an error here too. The game test content-check runs it on Hot Cargo's content and on the
    /// bad fixtures (tests/content).
    /// </summary>
    internal static List<string> CheckFolder(string contentDir, string mod)
    {
        // determinism: load code; the files are sorted.
        var files = Directory.EnumerateFiles(contentDir, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(p => new ContentCompiler.Source(Path.GetRelativePath(contentDir, p), File.ReadAllText(p))).ToList();
        if (files.Count == 0) return [$"error {contentDir}: no content files"];
        var refs = ContentCompiler.References([typeof(ContentRuntime).Assembly.Location, typeof(GameApp).Assembly.Location, typeof(App).Assembly.Location]);
        var result = ContentCompiler.Compile($"HotCargoCheck.{Safe(mod)}", files, GameIdsSource(), refs, typeof(ContentRuntime).Assembly.ManifestModule.ModuleVersionId);
        if (result.Image is null) return [.. result.Problems.Select(p => $"error {p.File}:{p.Line}: {p.Message}")];
        var context = new AssemblyLoadContext($"content check {mod}", isCollectible: true);
        try
        {
            var loaded = ContentLoader.Load(mod, context.LoadFromStream(new MemoryStream(result.Image)));
            var problems = loaded.Problems.Select(p => $"error {p}").Concat(ContentChecks.Check(loaded.Handles).Select(p => p.Line)).ToList();
            if (problems.Any(p => p.StartsWith("error", StringComparison.Ordinal))) return problems;
            var spawns = loaded.Handles.OfType<Spawn>().ToList();
            foreach (var s in spawns) SpawnTags[s] = ContentRuntimeModel.MetatypeId(mod, s.Id!, own: false);
            try
            {
                foreach (var m in loaded.Handles.OfType<Mission>())
                    try
                    {
                        var plan = new MissionPlan(m, mod, ContentRuntimeModel.MetatypeId(mod, m.Id!, own: false), result.Hash);
                        Prepare(plan);
                        ReadGenerator("check", plan.Metatype, Safe(m.FullId!), BoardGroup(plan));
                    }
                    catch (Exception ex) { problems.Add($"error {m.Name}: the binding failed: {ex.Message}"); }
                foreach (var s in spawns.Where(s => s.Definition is not (null or LegacySpawn)))
                    try { ReadGenerator("check", SpawnTags[s], Safe(s.FullId!), ContentSpawnText.Write(s, SpawnTag, "\t\t")); }
                    catch (Exception ex) { problems.Add($"error {s.Name}: the binding failed: {ex.Message}"); }
            }
            finally { foreach (var s in spawns) SpawnTags.Remove(s); }
            return problems;
        }
        finally
        {
            context.Unload();
            string written = Path.Combine(ModFolder, "check");
            if (Directory.Exists(written)) Directory.Delete(written, recursive: true);
        }
    }

    static void Report(string mod, bool own, IEnumerable<string> problems)
    {
        foreach (string p in problems)
        {
            Problems.Add($"{mod}: {p}");
            if (p.StartsWith("warning", StringComparison.Ordinal)) Log.Info($"content {mod}: {p}");
            // Spec 2658: an error turns off the mod's content. Hot Cargo's own content must load, so its errors stay in the overlay.
            else Errors.Report(own ? "Hot Cargo content" : $"content of {mod}", p);
        }
    }

    /// <summary>Spec 2653, 2658: the compile, from the cache when the files, the game IDs and the API are the same.</summary>
    static ContentCompiler.Result Compile(string mod, List<ContentCompiler.Source> files, string gameIds, List<Microsoft.CodeAnalysis.MetadataReference> refs, out bool cached)
    {
        var mvid = typeof(ContentRuntime).Assembly.ManifestModule.ModuleVersionId;
        string key = ContentCompiler.Hash(files, gameIds, mvid);
        string cache = Path.Combine(ModFolder, "cache", $"{Safe(mod)}-{key}.dll");
        if (File.Exists(cache))
        {
            cached = true;
            return new ContentCompiler.Result(File.ReadAllBytes(cache), [], key);
        }
        cached = false;
        var result = ContentCompiler.Compile($"HotCargoContent.{Safe(mod)}", files, gameIds, refs, mvid);
        if (result.Image is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
            File.WriteAllBytes(cache, result.Image);
        }
        return result;
    }

    static string Safe(string id) => string.Concat(id.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_'));

    /// <summary>Spec 2615: the game IDs of the loaded rules.</summary>
    static string GameIdsSource()
    {
        var rules = GameApp.Rules;
        var tags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sector in rules.CareerMode.SectorTypes)
            foreach (var s in AllSpawners(sector.SystemGenerator?.Spawners ?? []))
                if (s is SimObjectSpawner o)
                    foreach (var t in o.Tags ?? []) tags.Add(t.ToString());
        foreach (var d in rules.Doodads) foreach (var t in d.Tags ?? []) tags.Add(t.ToString());
        tags.UnionWith(ContentEffects.Tags);
        // Spawner tags of the mod's rules files outside the game rules tree (event spawns, chain missions), which content still names.
        // determinism: a load step; the files are sorted.
        foreach (string file in Directory.EnumerateFiles(Mod.ModRoot, "*.rules", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            CollectTags(new OTFile(file), tags);
        // Spec 2615: one line for each kind of game ID.
        return GameIds.Source(
        [
            new("Doodads", typeof(DoodadId), rules.Doodads.Select(d => d.ID.ToString())),
            new("Tags", typeof(Tag), tags),
            new("Resources", typeof(ResourceId), rules.Resources.Select(r => r.ID.ToString())),
            new("Parts", typeof(PartId), rules.Ships.SelectMany(s => s.PartsByID.Keys).Select(p => p.ToString())),
            new("Ships", typeof(ShipId), rules.BuiltinShips.Select(b => b.ID.ToString())),
            new("Factions", typeof(FactionId), rules.Factions.Select(f => f.ID.ToString())),
            new("Nebulas", typeof(NebulaId), rules.Nebulas.NebulaTypes.Select(n => n.ID.ToString())),
            new("Effects", typeof(PageEffect), Events.EventRunner.Effects.Keys),
            new("ShipTags", typeof(ShipTag), rules.BuiltinShips.SelectMany(b => b.Tags ?? []).Select(t => t.ToString())),
            new("ShipAis", typeof(ShipAiId), rules.ShipAIs.Keys.Select(k => k.ToString())),
            new("Hulks", typeof(HulkId), Events.Hulks.Kinds.Select(k => k.ID)),
        ]);
    }

    /// <summary>The values of every Tags list of a spawner (a group with a Type) in a rules file.</summary>
    static void CollectTags(OTNode node, HashSet<string> tags)
    {
        if (node is not OTParentNode parent) return;
        if (parent is OTGroupNode g && g.LocalChildren.Contains("Type") && g.LocalChildren.Contains("Tags") && g.LocalChildren["Tags"] is OTListNode list)
            foreach (var tag in list.LocalChildren.OfType<OTFieldNode>()) tags.Add(tag.Value);
        foreach (var child in parent.LocalChildren.OfType<OTNode>()) CollectTags(child, tags);
    }

    static IEnumerable<SimSpawner> AllSpawners(IEnumerable<SimSpawner> roots)
    {
        foreach (var s in roots)
        {
            yield return s;
            if (s is SimObjectSpawner { SubSpawners: { } subs })
                foreach (var sub in AllSpawners(subs)) yield return sub;
        }
    }

    // ---- Binding

    static void Bind(MissionPlan plan)
    {
        string category = Prepare(plan);
        GameApp.Rules.CareerMode.MissionMetatypes[new ID<MissionMetatype>(plan.Metatype)] = new MissionMetatype
        {
            NameKey = "HotCargoContent/Name",
            DescriptionKey = "HotCargoContent/Desc",
            CategoryID = new ID<MissionCategory>(category),
        };
        plan.Generator = ReadGenerator("missions", plan.Metatype, Safe(plan.Handle.FullId!), BoardGroup(plan));
    }

    /// <summary>Builds the tracks of a plan and returns the vanilla mission category of its offer.</summary>
    static string Prepare(MissionPlan plan)
    {
        plan.Tracks = [.. plan.Tree.Tracks.Select(steps => new TrackPlan(steps, Pays(steps)))];
        return plan.Definition.Offer switch
        {
            BoardOffer { List: Board.Bounty } => "bounties",
            var o => throw new InvalidOperationException($"{plan.Handle.Name}: the offer {o.GetType().Name} has no binding yet"),
        };
    }

    /// <summary>
    /// Writes a generator with these spawners as rules text in a folder of the mod's csharp/content folder and reads it with the vanilla
    /// reader. Every folder sits at the same depth, so the references of the rules text (ContentSpawnText) resolve from each.
    /// </summary>
    static SimulationGenerator ReadGenerator(string folder, string name, string node, string spawners)
    {
        string file = Path.Combine(ModFolder, folder, $"{name}.rules");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, $"{node}\n{{\n\tSpawners\n\t[\n{spawners}\t]\n}}\n");
        return App.ObjectTextSerializer.ReadFromPath<SimulationGenerator>(new OTFile(file), node) ?? throw new InvalidDataException($"{file}: no {node}");
    }

    /// <summary>The pay effects of a track in a fixed order: step by step, in the order in which the effects and rolls name them.</summary>
    static List<PayPlan> Pays(IReadOnlyList<Step> steps)
    {
        var pays = new List<PayPlan>();
        foreach (var step in steps)
        {
            var seen = new HashSet<Roll>();
            var todo = new Queue<(Effect Effect, Roll? First)>(step.Required.OnEndEffects.Select(e => (e, (Roll?)null)));
            while (todo.TryDequeue(out var item))
                switch (item.Effect)
                {
                    case PayEffect p when !pays.Any(x => ReferenceEquals(x.Effect, p)): pays.Add(new PayPlan(p, step, item.First)); break;
                    case RollEffect r when seen.Add(r.Roll):
                        foreach (var o in r.Roll.Required.Hit.Concat(r.Roll.Required.Miss))
                            foreach (var e in o.Do) todo.Enqueue((e, item.First ?? r.Roll));
                        break;
                }
        }
        return pays;
    }

    /// <summary>
    /// The board offer group: a group at the system center, the offer spawns placed from it, and the mission spawner at the nearest
    /// station of the offer's kind.
    /// </summary>
    static string BoardGroup(MissionPlan plan)
    {
        var def = plan.Definition;
        var board = (BoardOffer)def.Offer;
        var sb = new StringBuilder();
        sb.Append("\t\t{\n\t\t\tType = None\n\t\t\tTags = [hc_group_content]\n\t\t\tSuppressLocationAssertions = true\n\t\t\tSubSpawners\n\t\t\t[\n");
        foreach (var spawn in def.Spawns) sb.Append(ContentSpawnText.Write(spawn, SpawnTag, "\t\t\t\t"));
        string station = board.At switch
        {
            Station.Trade => "trade_station",
            _ => throw new InvalidOperationException($"{plan.Handle.Name}: no station tag for {board.At}"),
        };
        sb.Append("\t\t\t\t{\n\t\t\t\t\tType = Mission\n")
          .Append("\t\t\t\t\tMetatype = ").Append(plan.Metatype).Append('\n')
          .Append("\t\t\t\t\tSpawnAt = Tag\n\t\t\t\t\tSpawnAtTag = { Mode=Nearest; Tag=").Append(station).Append("; }\n")
          .Append("\t\t\t\t\tFaction = None\n")
          // A sequence keeps the vanilla mission shape: one root objective.
          .Append("\t\t\t\t\tObjectives = [").Append(Objective(plan, plan.Tree.Root is SequenceNode ? plan.Tree.Root : new SequenceNode([plan.Tree.Root]))).Append("]\n");
        sb.Append("\t\t\t\t\tRewards\n\t\t\t\t\t[\n");
        for (int i = 0; i < def.Pay.Count; i++)
            sb.Append("\t\t\t\t\t\t{ Type = HotCargoContentPay; Content = \"").Append(plan.Handle.FullId).Append("\"; Index = ").Append(i).Append(" }\n");
        if (def.Terms is { } terms)
        {
            sb.Append("\t\t\t\t\t\t{ Type = HotCargoContract");
            if (terms.AcceptFee is { } fee) sb.Append("; AcceptFee = ").Append(ContentSpawnText.Num(fee));
            if (terms.FlatHeat is { } heat) sb.Append("; FlatHeat = ").Append(ContentSpawnText.Num(heat));
            if (terms.TrailWeight is { } trail) sb.Append("; TrailWeight = ").Append(ContentSpawnText.Num(trail));
            if (terms.InformantChance is { } inf) sb.Append("; InformantChance = ").Append(ContentSpawnText.Num(inf));
            if (terms.RivalGroup is { } rival) sb.Append("; RivalGroup = \"").Append(rival).Append('"');
            sb.Append(" }\n");
        }
        sb.Append("\t\t\t\t\t]\n\t\t\t\t}\n\t\t\t]\n\t\t}\n");
        return sb.ToString();
    }

    /// <summary>Spec 2633: a node of the step tree as one vanilla objective, on one line.</summary>
    static string Objective(MissionPlan plan, StepNode node) => node switch
    {
        SequenceNode q => $"{{ Type = Sequential; SubObjectives = [{string.Join(", ", q.Items.Select(i => Objective(plan, i)))}] }}",
        AnyOrderNode a => $"{{ Type = AnyOrder; SubObjectives = [{string.Join(", ", a.Branches.Select(b => Objective(plan, b)))}] }}",
        CollectPayNode => "{ Type = ReceiveRewards }",
        TrackNode t => $"{{ Type = HotCargoContent; Content = \"{plan.Handle.FullId}\"; Track = {t.Index} }}",
        VanillaDefeatNode v => DefeatShips(v.Defeat),
        _ => throw new InvalidOperationException($"{plan.Handle.Name}: unknown step node {node.GetType().Name}"),
    };

    /// <summary>A vanilla DefeatShips of an offer spawn. Hot Cargo targets do not surrender (vanilla bounties allow it).</summary>
    static string DefeatShips(DefeatStep d)
    {
        var target = d.Target.Required;
        int max = Math.Max(target.Count, target.CountMax);
        string area = d.Area is { } a ? $"; TargetAreaTag = {{ Mode = Latest; Tag = {SpawnTag(a)} }}; AutoDiscoverTargetArea = true" : "";
        return $"{{ Type = DefeatShips; TargetsTag = {{ Tag = {SpawnTag(d.Target)}; Max = {max} }}{area}; AllowSurrender = false }}";
    }

    /// <summary>The generator of a spawn that an outcome runs.</summary>
    internal static SimulationGenerator Generator(Spawn spawn)
    {
        if (Generators.TryGetValue(spawn, out var g)) return g;
        g = spawn.Required switch
        {
            LegacySpawn l => App.ObjectTextSerializer.ReadFromPath<SimulationGenerator>(new OTFile(Path.Combine(Mod.ModRoot, l.File)), l.Node)
                ?? throw new InvalidDataException($"{spawn.Name}: no {l.Node} in {l.File}"),
            _ => ReadGenerator("spawns", SpawnTag(spawn), Safe(spawn.FullId!), ContentSpawnText.Write(spawn, SpawnTag, "\t\t")),
        };
        if (g.Spawners is not { Length: > 0 }) throw new InvalidDataException($"{spawn.Name}: the generator has no spawners");
        return Generators[spawn] = g;
    }

    /// <summary>True for the metatype of a content mission.</summary>
    internal static bool IsContent(string metatype) => Plans.Values.Any(p => p.Metatype == metatype);

    internal static string SpawnTag(Spawn spawn) =>
        SpawnTags.TryGetValue(spawn, out var tag) ? tag : throw new InvalidOperationException($"{spawn.Name}: no spawn tag; the spawn is not loaded");


    /// <summary>Spec 2627: a vanilla reward for a pay definition at a tier, with the factor applied.</summary>
    internal static Reward? CreateReward(PayDef pay, VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, Range<int>? tier, Tunables t)
    {
        float fame = pay is FamePay fp ? fp.Factor(t) : 0f;
        if (!RewardSpawners.TryGetValue((pay, fame), out var spawner))
        {
            string body = pay switch
            {
                MoneyPay => "{ Type = Money; MoneyPerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardMoneyPerTier; RoundToMultiple = 500 }",
                FamePay => $"{{ Type = Fame; FamePerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardFamePerTier; MaxFamePerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardMaxFamePerTier; FamePerTierMultiplier = {ContentSpawnText.Num(fame)} }}",
                _ => throw new InvalidOperationException($"unknown pay {pay.GetType().Name}"),
            };
            string file = Path.Combine(ModFolder, "pay", $"{pay.GetType().Name}-{RewardSpawners.Count}.rules");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, $"Pay {body}\n");
            spawner = App.ObjectTextSerializer.ReadFromPath<RewardSpawner>(new OTFile(file), "Pay") ?? throw new InvalidDataException($"{file}: no Pay");
            RewardSpawners[(pay, fame)] = spawner;
        }
        var reward = spawner.CreateReward(mission, rand, objects, loc, tier, null);
        if (reward is MoneyReward m && pay is MoneyPay money) m.Money = (int)(Math.Round(m.Money * money.Factor(t) / 500.0) * 500);
        return reward;
    }

    // ---- Board offers

    /// <summary>
    /// Spec 2626: rolls each board offer right after a system generates, in its own stream from the system seed and the mission ID.
    /// Sim.Rand gets its state back after, so a board offer never moves the rest of the system. Only a system's first generation.
    /// </summary>
    [HarmonyPatch(typeof(CareerSimModeManager), nameof(CareerSimModeManager.InitSimRoot))]
    static class BoardOfferPatch
    {
        static void Postfix(CareerSimModeManager __instance) => Errors.Guard("content board offers", () =>
        {
            if (!Activation.IsModEnabled() || Dev.TestWorld.MissionsOff(__instance.Sim.Game)) return;
            var sim = __instance.Sim;
            var t = sim.Game is { } game ? TunablesFor(game) : Defaults;
            foreach (var plan in Plans.Values.OrderBy(p => p.Handle.FullId, StringComparer.Ordinal))
            {
                if (plan.Definition.Offer is not BoardOffer board || plan.Generator is null) continue;
                var rand = new FastRand(__instance.MapNodeData.RandomSeed ^ ContentRuntimeModel.StableHash(plan.Handle.FullId!));
                if (rand.Single() >= board.Chance(t)) continue;
                SpawnOffer(sim, plan, rand, default);
                Log.Info($"content offer spawned: {plan.Handle.FullId}");
            }
        });
    }

    /// <summary>Spawns a mission's offer group at a root location. Sim.Rand gets its state back after (spec 2626).</summary>
    internal static void SpawnOffer(SimRoot sim, MissionPlan plan, Rand rand, Vector2 root)
    {
        var mode = (CareerSimModeManager)sim.Mode;
        sim.Rand.GetState(out ulong a, out ulong b);
        try
        {
            var parentTree = new List<SimSpawner.SpawnedObject> { new(root) };
            uint batch = 0, fleet = 0;
            foreach (var g in plan.Generator!.Spawners.OfType<SimObjectSpawner>())
                g.Spawn(sim, rand, parentTree, 0, ref batch, ref fleet, loadInstantly: true, [], Missions.MissionArea.ExistingSpawnTags(sim), mode.GetSpawnFlags(), 0f);
        }
        finally
        {
            sim.Rand.SetState(a, b);
        }
    }

    /// <summary>Spec 2657: the content hash goes into the vanilla rules hash, so the join check refuses a client whose content differs.</summary>
    [HarmonyPatch(typeof(Rules), nameof(Rules.RulesHash), MethodType.Getter)]
    static class RulesHashPatch
    {
        static void Postfix(ref int __result)
        {
            if (Hash != 0) __result = unchecked((int)((ulong)(uint)__result * 31UL ^ Hash ^ (Hash >> 32)));
        }
    }
}
