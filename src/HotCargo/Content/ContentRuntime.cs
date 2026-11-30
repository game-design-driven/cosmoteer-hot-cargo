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
    /// <summary>A bound content mission: its definition, the steps that the content objective runs, and its pay effects in order.</summary>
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
        public IReadOnlyList<Step> Steps { get; } = [.. handle.Required.Steps.Where(s => s.Definition is not CollectPayStep)];
        public IReadOnlyList<Spawn> OfferSpawns { get; } = handle.Required.Spawns;
        /// <summary>Spec 2627: true when the pay waits at a station (the last step is CollectPay); false when it pays at the site.</summary>
        public bool PaysAtStation { get; } = handle.Required.Steps.Count > 0 && handle.Required.Steps[^1].Definition is CollectPayStep;
        public List<PayEffect> PayEffects { get; } = [];
        public SimulationGenerator? Generator { get; set; }

        /// <summary>The spawner tag of an offer spawn (spec 2617). Searched once, in the batch that spawns it; then the state holds the object.</summary>
        public string Tag(Spawn spawn) => $"{Metatype}_{ContentLoader.Snake(spawn.Id!.Replace('.', '_'))}";
    }

    static readonly Dictionary<string, MissionPlan> Plans = new(StringComparer.Ordinal);
    static readonly Dictionary<Spawn, SimulationGenerator> Generators = [];
    static readonly Dictionary<PayDef, RewardSpawner> RewardSpawners = [];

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
        foreach (var b in rules.BuiltinShips) foreach (var t in b.Tags ?? []) tags.Add(t.ToString());
        foreach (var d in rules.Doodads) foreach (var t in d.Tags ?? []) tags.Add(t.ToString());
        tags.UnionWith(ContentEffects.Tags);
        // Spawner tags of the mod's rules files outside the game rules tree (event spawns, chain missions), which content still names.
        // determinism: a load step; the files are sorted.
        foreach (string file in Directory.EnumerateFiles(Mod.ModRoot, "*.rules", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            CollectTags(new OTFile(file), tags);
        return GameIds.Source(new Dictionary<GameIds.Kind, IEnumerable<string>>
        {
            [GameIds.Kind.Doodads] = rules.Doodads.Select(d => d.ID.ToString()),
            [GameIds.Kind.Tags] = tags,
            [GameIds.Kind.Resources] = rules.Resources.Select(r => r.ID.ToString()),
            [GameIds.Kind.Parts] = rules.Ships.SelectMany(s => s.PartsByID.Keys).Select(p => p.ToString()),
            [GameIds.Kind.Ships] = rules.BuiltinShips.Select(b => b.ID.ToString()),
            [GameIds.Kind.Factions] = rules.Factions.Select(f => f.ID.ToString()),
            [GameIds.Kind.Nebulas] = rules.Nebulas.NebulaTypes.Select(n => n.ID.ToString()),
            [GameIds.Kind.Effects] = Events.EventRunner.Effects.Keys,
            [GameIds.Kind.Hulks] = Events.Hulks.Kinds.Select(k => k.ID),
        });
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
        var def = plan.Definition;
        CollectPay(plan);
        string category = def.Offer switch
        {
            BoardOffer { List: Board.Bounty } => "bounties",
            _ => throw new InvalidOperationException($"{plan.Handle.Name}: the offer {def.Offer.GetType().Name} has no binding yet"),
        };
        GameApp.Rules.CareerMode.MissionMetatypes[new ID<MissionMetatype>(plan.Metatype)] = new MissionMetatype
        {
            NameKey = "HotCargoContent/Name",
            DescriptionKey = "HotCargoContent/Desc",
            CategoryID = new ID<MissionCategory>(category),
        };
        string node = Safe(plan.Handle.FullId!);
        string text = $"{node}\n{{\n\tSpawners\n\t[\n{BoardGroup(plan)}\t]\n}}\n";
        string file = Path.Combine(ModFolder, "missions", $"{plan.Metatype}.rules");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        plan.Generator = App.ObjectTextSerializer.ReadFromPath<SimulationGenerator>(new OTFile(file), node)
            ?? throw new InvalidDataException($"{file}: no {node}");
    }

    /// <summary>The pay effects of a mission in a fixed order: the order in which its rolls name them.</summary>
    static void CollectPay(MissionPlan plan)
    {
        var seen = new HashSet<Roll>();
        var todo = new Queue<Roll>(plan.Steps.Select(s => s.Required.ArriveRoll).OfType<Roll>());
        while (todo.TryDequeue(out var roll))
        {
            if (!seen.Add(roll)) continue;
            foreach (var o in roll.Required.Hit.Concat(roll.Required.Miss))
                foreach (var e in o.Do)
                    switch (e)
                    {
                        case PayEffect p: if (!plan.PayEffects.Any(x => ReferenceEquals(x, p))) plan.PayEffects.Add(p); break;
                        case RollEffect r: todo.Enqueue(r.Roll); break;
                    }
        }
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
        foreach (var spawn in plan.OfferSpawns) sb.Append(SpawnText(plan, spawn, "\t\t\t\t"));
        string station = board.At switch
        {
            Station.Trade => "trade_station",
            _ => throw new InvalidOperationException($"{plan.Handle.Name}: no station tag for {board.At}"),
        };
        sb.Append("\t\t\t\t{\n\t\t\t\t\tType = Mission\n")
          .Append("\t\t\t\t\tMetatype = ").Append(plan.Metatype).Append('\n')
          .Append("\t\t\t\t\tSpawnAt = Tag\n\t\t\t\t\tSpawnAtTag = { Mode=Nearest; Tag=").Append(station).Append("; }\n")
          .Append("\t\t\t\t\tFaction = None\n")
          .Append("\t\t\t\t\tObjectives\n\t\t\t\t\t[\n\t\t\t\t\t\t{\n\t\t\t\t\t\t\tType = Sequential\n\t\t\t\t\t\t\tSubObjectives\n\t\t\t\t\t\t\t[\n")
          .Append("\t\t\t\t\t\t\t\t{ Type = HotCargoContent; Content = \"").Append(plan.Handle.FullId).Append("\" }\n");
        if (plan.PaysAtStation) sb.Append("\t\t\t\t\t\t\t\t{ Type = ReceiveRewards }\n");
        sb.Append("\t\t\t\t\t\t\t]\n\t\t\t\t\t\t}\n\t\t\t\t\t]\n");
        if (def.Terms is { } terms)
        {
            sb.Append("\t\t\t\t\tRewards\n\t\t\t\t\t[\n\t\t\t\t\t\t{ Type = HotCargoContract");
            if (terms.AcceptFee is { } fee) sb.Append("; AcceptFee = ").Append(Num(fee));
            if (terms.FlatHeat is { } heat) sb.Append("; FlatHeat = ").Append(Num(heat));
            if (terms.TrailWeight is { } trail) sb.Append("; TrailWeight = ").Append(Num(trail));
            if (terms.InformantChance is { } inf) sb.Append("; InformantChance = ").Append(Num(inf));
            if (terms.RivalGroup is { } rival) sb.Append("; RivalGroup = \"").Append(rival).Append('"');
            sb.Append(" }\n\t\t\t\t\t]\n");
        }
        sb.Append("\t\t\t\t}\n\t\t\t]\n\t\t}\n");
        return sb.ToString();
    }

    static string SpawnText(MissionPlan plan, Spawn spawn, string indent)
    {
        var def = spawn.Required;
        if (def.Anchor != Anchor.SystemCenter) throw new InvalidOperationException($"{spawn.Name}: an offer spawn starts at the system center");
        var sb = new StringBuilder();
        sb.Append(indent).Append("{\n");
        void Line(string s) => sb.Append(indent).Append('\t').Append(s).Append('\n');
        switch (def)
        {
            case MarkerSpawn m:
                Line("Type = Doodads");
                Line($"DoodadType = {m.Doodad.Value}");
                Line($"ScaleFactor = {Num(m.Size)}");
                if (m.Hidden)
                {
                    Line("ShowOnlyInFog = true");
                    Line("Undiscovered = true");
                    Line("HideIfUnexplored = true");
                }
                break;
            default:
                throw new InvalidOperationException($"{spawn.Name}: the spawn kind {def.GetType().Name} cannot spawn with an offer yet");
        }
        Line($"Tags = [{plan.Tag(spawn)}]");
        Line($"Distance = [{Num(def.Distance.Start.Value)}, {Num(def.Distance.End.Value)}]");
        if (def.AwayFrom.Count > 0) Line($"MinDistanceFromTags = [{string.Join(", ", def.AwayFrom.Select(a => $"[{a.Tag.Value}, {Num(a.Distance)}]"))}]");
        if (def.AwayFromNebulas.Count > 0) Line($"MinDistanceFromNebulas = [{string.Join(", ", def.AwayFromNebulas.Select(a => $"[{a.Nebula.Value}, {Num(a.Distance)}]"))}]");
        Line("SuppressLocationAssertions = true");
        sb.Append(indent).Append("}\n");
        return sb.ToString();
    }

    static string Num(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>The generator of a spawn that an outcome runs.</summary>
    internal static SimulationGenerator Generator(Spawn spawn)
    {
        if (Generators.TryGetValue(spawn, out var g)) return g;
        g = spawn.Required switch
        {
            LegacySpawn l => App.ObjectTextSerializer.ReadFromPath<SimulationGenerator>(new OTFile(Path.Combine(Mod.ModRoot, l.File)), l.Node)
                ?? throw new InvalidDataException($"{spawn.Name}: no {l.Node} in {l.File}"),
            var d => throw new InvalidOperationException($"{spawn.Name}: the spawn kind {d.GetType().Name} cannot spawn from an outcome yet"),
        };
        if (g.Spawners is not { Length: > 0 }) throw new InvalidDataException($"{spawn.Name}: the generator has no spawners");
        return Generators[spawn] = g;
    }

    /// <summary>Spec 2627: a vanilla reward for a pay definition at a tier, with the factor applied.</summary>
    internal static Reward? CreateReward(PayDef pay, VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, int tier, Tunables t)
    {
        if (!RewardSpawners.TryGetValue(pay, out var spawner))
        {
            string body = pay switch
            {
                MoneyPay => "{ Type = Money; MoneyPerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardMoneyPerTier; RoundToMultiple = 500 }",
                FamePay f => $"{{ Type = Fame; FamePerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardFamePerTier; MaxFamePerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardMaxFamePerTier; FamePerTierMultiplier = {Num(f.Factor)} }}",
                _ => throw new InvalidOperationException($"unknown pay {pay.GetType().Name}"),
            };
            string file = Path.Combine(ModFolder, "pay", $"{pay.GetType().Name}-{RewardSpawners.Count}.rules");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, $"Pay {body}\n");
            spawner = App.ObjectTextSerializer.ReadFromPath<RewardSpawner>(new OTFile(file), "Pay") ?? throw new InvalidDataException($"{file}: no Pay");
            RewardSpawners[pay] = spawner;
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
