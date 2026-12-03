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
    /// <summary>A pay effect of a mission: the step whose end leads to it, and the first roll on the way (null: the step pays directly).</summary>
    internal sealed record PayPlan(PayEffect Effect, Step Step, Roll? FirstRoll);

    /// <summary>A bound content mission: its definition, its objective tree, and its pay effects.</summary>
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
        /// <summary>The pay effects of the mission in a fixed order: track by track, step by step (spec 2627).</summary>
        public IReadOnlyList<PayPlan> Pays { get; set; } = [];
        /// <summary>The waves of the mission's outcomes that want a target (spec 36, 137), by full spawn name.</summary>
        public IReadOnlyDictionary<string, WaveFocus> WaveFoci => _waveFoci ??= OutcomeSpawns(Tree)
            .Where(s => s.Required is WaveSpawn { Wants: not null }).Distinct().ToDictionary(s => s.Name, s => ((WaveSpawn)s.Required).Wants!);
        IReadOnlyDictionary<string, WaveFocus>? _waveFoci;

        /// <summary>The spawns that the outcomes of the steps make, also through rolls.</summary>
        static IEnumerable<Spawn> OutcomeSpawns(StepTree tree)
        {
            var seen = new HashSet<Roll>();
            var todo = new Stack<Effect>(tree.Flatten().SelectMany(s => s.Step.Required.AllEffects));
            while (todo.TryPop(out var e))
                switch (e)
                {
                    case SpawnsEffect s: yield return s.Spawn; break;
                    case RollEffect r when seen.Add(r.Roll):
                        foreach (var o in r.Roll.Required.Hit.Concat(r.Roll.Required.Miss))
                            foreach (var x in o.Do) todo.Push(x);
                        break;
                }
        }
        /// <summary>The offer group: a board or slot offer, an outcome mission, or a Station stage.</summary>
        public SimulationGenerator? Generator { get; set; }
        /// <summary>Spec 2628: a stage mission straight into the log (a Return or Arrival stage). Null for any other offer.</summary>
        public SimulationGenerator? LogGenerator { get; set; }

        /// <summary>The spawner tag of an offer spawn (spec 2617). Searched once, in the batch that spawns it; then the state holds the object.</summary>
    }

    static readonly Dictionary<string, MissionPlan> Plans = new(StringComparer.Ordinal); // static-state: process-lifetime compiled content mission registry
    static readonly Dictionary<Spawn, SimulationGenerator> Generators = []; // static-state: process-lifetime compiled content spawn generator cache
    /// <summary>Spec 2617: the spawner tag of each content spawn.</summary>
    static readonly Dictionary<Spawn, string> SpawnTags = []; // static-state: process-lifetime compiled content spawn tag map
    /// <summary>A reward spawner for each pay definition and fame factor: the factor is a tunable, so one pay can need more than one.</summary>
    static readonly Dictionary<(PayDef, float), RewardSpawner> RewardSpawners = []; // static-state: process-lifetime compiled content reward spawner cache

    /// <summary>Spec 2674: the load of the content, for the telemetry event content.loaded.</summary>
    internal sealed record ContentLoad(int Stories, int Missions, long LoadMs, int Warnings, int Errors);
    internal static ContentLoad? Load { get; private set; } // static-state: process-lifetime compiled content load result

    /// <summary>The ID of Hot Cargo's own content: the prefix of every full content ID (spec 2655).</summary>
    const string OwnMod = Mod.HarmonyId;

    /// <summary>Every content problem of the last load, for the log, the overlay and the tests.</summary>
    internal static readonly List<string> Problems = []; // static-state: boot-time content load diagnostics
    /// <summary>Spec 2657: the content hash that the rules hash mixes in.</summary>
    internal static ulong Hash { get; private set; } // static-state: process-lifetime compiled content hash
    internal static IReadOnlyCollection<MissionPlan> All => Plans.Values;

    internal static MissionPlan? TryPlan(string fullId) => Plans.GetValueOrDefault(fullId);

    internal static MissionPlan Plan(string fullId) =>
        TryPlan(fullId) ?? throw new InvalidOperationException($"no content mission '{fullId}' is loaded");

    static readonly Tunables Defaults = new();

    internal static Tunables TunablesFor(GameRoot game) => Run.Current is { } run && run.Game == game ? run.T : Defaults;

    /// <summary>
    /// Spec 2652: binds, checks and registers Hot Cargo's mission content: the stories in mod/content, which compile with the mod. The
    /// checks read the loaded rules (the game IDs, spec 2615) and run the binding of every mission and spawn, so an error stops the
    /// content before any run, with the handle that has it.
    /// </summary>
    internal static void LoadAll()
    {
        Plans.Clear();
        Generators.Clear();
        SpawnTags.Clear();
        RewardSpawners.Clear();
        Problems.Clear();
        Events.EventLibrary.ContentSpawns = null;
        var sw = System.Diagnostics.Stopwatch.StartNew(); // determinism: load timing for the log only.
        var loaded = ContentLoader.Load(OwnMod, StoryTypes().Where(t => t.Namespace != FixtureNamespace));
        var problems = loaded.Problems.Select(p => $"error {p}").Concat(ContentChecks.Check(loaded.Handles, KnownIds()).Select(p => p.Line)).ToList();
        var pages = new List<Events.EventRules>();
        var chains = new List<Chains.ChainRules>();
        if (!problems.Any(IsError))
        {
            // The plans come first: a page outcome names the metatype of the mission that it starts.
            // Spec 2628: every chain stage mission shares the chain metatype; the stage names it.
            foreach (var m in loaded.Handles.OfType<Mission>())
                Plans[m.FullId!] = new MissionPlan(m, OwnMod, m.Required.Offer is StageOffer ? Chains.ChainLibrary.Metatype.ToString() : ContentRuntimeModel.MetatypeId(OwnMod, m.Id!, own: true), Version);
            foreach (var s in loaded.Handles.OfType<Spawn>()) SpawnTags[s] = ContentRuntimeModel.MetatypeId(OwnMod, s.Id!, own: true);
            // Spec 2624: the spawns that pages, hulk kinds and the test command ev_spawn name, by their ID. Before the binding: a page check reads them.
            Events.EventLibrary.ContentSpawns = loaded.Handles.OfType<Spawn>().Where(WritesRules).ToDictionary(s => s.Id!, s => (Func<SimulationGenerator>)(() => Generator(s)), StringComparer.Ordinal);
            foreach (var k in Events.Hulks.Kinds.Where(k => k.Spawn.Length > 0 && !Events.EventLibrary.ContentSpawns.ContainsKey(k.Spawn)))
                problems.Add($"error hulk kind {k.ID}: its Spawn '{k.Spawn}' is no content spawn ID");
            // The bound plans come before the chains: a chain stage holds the generators of its mission.
            foreach (var plan in Plans.Values)
                try { Bind(plan); }
                catch (Exception ex) { problems.Add($"error {plan.Handle.Name}: the binding failed: {Messages(ex)}"); }
            pages.AddRange(loaded.Handles.OfType<Page>().Where(h => h.Definition is not null).Select(h => ContentPages.Page(h, own: true)));
            foreach (var chain in loaded.Handles.OfType<Chain>().Where(h => h.Definition is not null))
                try { chains.Add(ContentPages.Chain(chain, own: true)); }
                catch (Exception ex) { problems.Add($"error {chain.Name}: the binding failed: {Messages(ex)}"); }
            foreach (var s in loaded.Handles.OfType<Spawn>().Where(WritesRules))
                try { Generator(s); }
                catch (Exception ex) { problems.Add($"error {s.Name}: the binding failed: {Messages(ex)}"); }
            problems.AddRange(IconProblems(GameApp.Rules.TextSprites.Keys));
        }
        BindSlots(problems, loaded.Handles);
        Core.ContentOffers.StationVisited = StationVisit;
        if (problems.Any(IsError)) Plans.Clear();
        Hash = ContentRuntimeModel.StableHash(Version);
        Events.EventLibrary.FromContent = pages;
        Chains.ChainLibrary.FromContent = chains;
        foreach (string p in problems)
        {
            Problems.Add(p);
            // Spec 2658: Hot Cargo's own content must load, so its errors stay in the overlay.
            if (IsError(p)) Errors.Report("Hot Cargo content", p); else Log.Info($"content: {p}");
        }
        int errors = problems.Count(IsError);
        Load = new ContentLoad(loaded.Stories.Count, Plans.Count, sw.ElapsedMilliseconds, problems.Count - errors, errors);
        Log.Info($"content: {loaded.Stories.Count} stories, {loaded.Handles.Count} handles, {Plans.Count} missions bound, {sw.ElapsedMilliseconds} ms, {Problems.Count} problems");
    }

    static bool IsError(string problem) => problem.StartsWith("error", StringComparison.Ordinal);

    /// <summary>The bad content of the game test content-check (tests/content): it compiles with the mod, and the content load skips it.</summary>
    /// <summary>Spec 2657: the content version, the module version ID of HotCargo.dll. A deterministic build gives the same source the same ID.</summary>
    static readonly string Version = typeof(ContentRuntime).Assembly.ManifestModule.ModuleVersionId.ToString("N");

    const string FixtureNamespace = "HotCargo.Content.Fixtures";

    static IEnumerable<Type> StoryTypes() => typeof(ContentRuntime).Assembly.GetTypes().Where(t => typeof(Story).IsAssignableFrom(t) && !t.IsAbstract);

    /// <summary>
    /// Spec 2667: checks one fixture story like the content load (the load checks, the game IDs and the binding) and keeps nothing: no
    /// plan, no metatype, no page.
    /// </summary>
    internal static List<string> CheckFixture(string name, System.Reflection.Assembly? fixtureAssembly = null)
    {
        const string mod = "test.fixture";
        var asm = fixtureAssembly ?? typeof(ContentRuntime).Assembly;
        var type = asm.GetTypes().SingleOrDefault(t => typeof(Story).IsAssignableFrom(t) && !t.IsAbstract && t.Namespace == FixtureNamespace && t.Name == name)
            ?? throw new InvalidOperationException($"no content fixture '{name}' in {FixtureNamespace}");
        var loaded = ContentLoader.Load(mod, [type]);
        var problems = loaded.Problems.Select(p => $"error {p}").Concat(ContentChecks.Check(loaded.Handles, KnownIds()).Select(p => p.Line)).ToList();
        if (problems.Any(IsError)) return problems;
        var spawns = loaded.Handles.OfType<Spawn>().ToList();
        foreach (var s in spawns) SpawnTags[s] = ContentRuntimeModel.MetatypeId(mod, s.Id!, own: false);
        try
        {
            foreach (var m in loaded.Handles.OfType<Mission>())
                try
                {
                    var plan = new MissionPlan(m, mod, ContentRuntimeModel.MetatypeId(mod, m.Id!, own: false), "fixture");
                    Prepare(plan);
                    ReadGenerator(Safe(m.FullId!), OfferGroup(plan));
                }
                catch (Exception ex) { problems.Add($"error {m.Name}: the binding failed: {Messages(ex)}"); }
            foreach (var s in spawns.Where(WritesRules))
                try { ReadGenerator(Safe(s.FullId!), ContentSpawnText.Write(s, SpawnTag, "\t\t")); }
                catch (Exception ex) { problems.Add($"error {s.Name}: the binding failed: {Messages(ex)}"); }
        }
        finally { foreach (var s in spawns) SpawnTags.Remove(s); }
        return problems;
    }

    static string Safe(string id) => string.Concat(id.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_'));

    /// <summary>Spec 2615: the game IDs of the loaded rules (vanilla and every mod), by ID type, for the content check.</summary>
    static Dictionary<Type, IReadOnlySet<string>> KnownIds()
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
        static IReadOnlySet<string> Set(IEnumerable<string> ids) => ids.ToHashSet(StringComparer.Ordinal);
        // One line for each kind of game ID.
        return new()
        {
            [typeof(DoodadId)] = Set(rules.Doodads.Select(d => d.ID.ToString())),
            [typeof(Tag)] = tags,
            [typeof(ResourceId)] = Set(rules.Resources.Select(r => r.ID.ToString())),
            [typeof(PartId)] = Set(rules.Ships.SelectMany(s => s.PartsByID.Keys).Select(p => p.ToString())),
            [typeof(ShipId)] = Set(rules.BuiltinShips.Select(b => b.ID.ToString())),
            [typeof(FactionId)] = Set(rules.Factions.Select(f => f.ID.ToString())),
            [typeof(NebulaId)] = Set(rules.Nebulas.NebulaTypes.Select(n => n.ID.ToString())),
            [typeof(PageEffect)] = Set(Events.EventRunner.Effects.Keys),
            [typeof(ShipTag)] = Set(rules.BuiltinShips.SelectMany(b => b.Tags ?? []).Select(t => t.ToString())),
            [typeof(ShipAiId)] = Set(rules.ShipAIs.Keys.Select(k => k.ToString())),
            [typeof(HulkId)] = Set(Events.Hulks.Kinds.Select(k => k.ID)),
            [typeof(SpawnFlag)] = Set(rules.CareerMode.SectorTypes.SelectMany(t => t.SpawnFlags ?? []).Select(f => f.ToString())),
        };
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
        string? category = Prepare(plan);
        // A stage mission has the chain metatype of mod/chains/actions.rules.
        if (category is not null)
            GameApp.Rules.CareerMode.MissionMetatypes[new ID<MissionMetatype>(plan.Metatype)] = new MissionMetatype
            {
                NameKey = "HotCargoContent/Name",
                DescriptionKey = "HotCargoContent/Desc",
                CategoryID = new ID<MissionCategory>(category),
            };
        plan.Generator = ReadGenerator(Safe(plan.Handle.FullId!), OfferGroup(plan));
        if (plan.Definition.Offer is StageOffer) plan.LogGenerator = ReadGenerator(Safe(plan.Handle.FullId!) + "_log", OfferGroup(plan, stageLog: true));
        // Spec 2626: a page outcome names the mission by its metatype, as it names a content spawn by its ID, and spawns it as a board offer
        // spawns (the same objects of the world), at the place of the player who chose.
        if (plan.Definition.Offer is FromOutcomeOffer) Events.EventLibrary.AddMission(plan.Metatype, (sim, rand, at) => SpawnOffer(sim, plan, rand, at));
    }

    /// <summary>
    /// Spec 2613: binds each slot to the one handle that fills it: a mission through its offer, a page or a spawn through its Slot. An
    /// empty slot, or one that two handles fill, is an error.
    /// </summary>
    static void BindSlots(List<string> problems, IReadOnlyList<Handle> handles)
    {
        foreach (var slot in Core.Slots.All)
        {
            IReadOnlyList<Handle> fills = slot switch
            {
                Core.MissionSlot m => [.. Plans.Values.Where(p => p.Definition.Offer is FromOutcomeOffer { Slot: { } s } && s == m || p.Definition.Offer is BoardOffer { Slot: { } b } && b == m).Select(p => p.Handle)],
                Core.PageSlot p => [.. handles.OfType<Page>().Where(h => h.Definition?.Slot == p)],
                Core.SpawnSlot sp => [.. handles.OfType<Spawn>().Where(h => h.Definition?.Slot == sp)],
                _ => throw new InvalidOperationException($"slot {slot.Name}: no binding for a {slot.GetType().Name}"),
            };
            switch (slot)
            {
                case Core.MissionSlot m: (m.Bound, m.Metatype) = (null, null); break;
                case Core.PageSlot p: p.Bound = null; break;
                case Core.SpawnSlot sp: sp.Bound = null; break;
            }
            if (fills.Count != 1)
            {
                // With an error elsewhere, no plan is bound, so an empty mission slot says nothing new.
                if (fills.Count > 1 || !problems.Any(IsError))
                    problems.Add($"error slot {slot.Name}: {(fills.Count == 0 ? "no content fills it" : $"{string.Join(", ", fills.Select(h => h.Name))} fill it; one handle fills a slot")}");
                continue;
            }
            switch (slot)
            {
                case Core.MissionSlot m:
                    var plan = Plans[fills[0].FullId!];
                    m.Metatype = new ID<MissionMetatype>(plan.Metatype);
                    m.Bound = (sim, rand, at) => SpawnOffer(sim, plan, rand, at) is not null;
                    break;
                case Core.PageSlot p:
                    p.Bound = ContentPages.PageId((Page)fills[0], own: true);
                    break;
                case Core.SpawnSlot sp:
                    var spawn = (Spawn)fills[0];
                    if (!WritesRules(spawn)) problems.Add($"error slot {slot.Name}: {spawn.Name} is no spawn that the content writes");
                    else sp.Bound = () => Generator(spawn);
                    break;
            }
        }
    }

    /// <summary>Spec 2628: the generator of a stage mission for the stage's where: the station offer, or straight into the log.</summary>
    internal static SimulationGenerator StageGenerator(Mission m, Chains.StageWhere where)
    {
        var plan = Plan(m.FullId ?? throw new InvalidOperationException($"{m.Name}: a mission without an ID"));
        if (plan.Definition.Offer is not StageOffer) throw new InvalidOperationException($"{m.Name}: a chain stage names only a mission with Offers.Stage");
        return (where == Chains.StageWhere.Station ? plan.Generator : plan.LogGenerator) ?? throw new InvalidOperationException($"{m.Name}: the stage mission is not bound");
    }

    /// <summary>
    /// The mission list shows a content mission with the text sprite of its metatype (Ux/MissionSelect.Badge, mod/ux/actions.rules) and
    /// shows nothing for a missing sprite. So the load checks both ways: each mission has its sprite, and each such sprite has its mission.
    /// A chain stage shows the chain icon.
    /// </summary>
    static IEnumerable<string> IconProblems(IEnumerable<string> sprites)
    {
        const string prefix = Ui.MissionTitle.IconPrefix + ContentRuntimeModel.MetatypePrefix;
        var missions = Plans.Values.Where(p => p.Definition.Offer is not StageOffer).Select(p => p.Metatype).ToHashSet(StringComparer.Ordinal);
        var icons = sprites.Where(s => s.StartsWith(prefix, StringComparison.Ordinal)).Select(s => s[Ui.MissionTitle.IconPrefix.Length..]).ToHashSet(StringComparer.Ordinal);
        foreach (string m in missions.Except(icons).Order(StringComparer.Ordinal))
            yield return $"error mission {m}: no text sprite {Ui.MissionTitle.IconPrefix}{m} in mod/ux/actions.rules";
        foreach (string i in icons.Except(missions).Order(StringComparer.Ordinal))
            yield return $"error text sprite {Ui.MissionTitle.IconPrefix}{i}: no content mission has the metatype {i}";
    }

    /// <summary>Spec 2626: the spawn name of a mission that a page outcome starts (its metatype; Bind adds its start to the events).</summary>
    internal static string OutcomeMission(Mission m)
    {
        var plan = Plan(m.FullId ?? throw new InvalidOperationException($"{m.Name}: a mission without an ID"));
        return plan.Definition.Offer is FromOutcomeOffer ? plan.Metatype
            : throw new InvalidOperationException($"{m.Name}: a page outcome starts only a mission with Offers.FromOutcome");
    }

    /// <summary>Builds the pay effects of a plan and returns the vanilla mission category of its offer; null for a stage mission (the chain metatype).</summary>
    static string? Prepare(MissionPlan plan)
    {
        plan.Pays = Pays(plan.Tree.Tracks.SelectMany(steps => steps).ToList());
        return plan.Definition.Offer switch
        {
            BoardOffer board => ContentLoader.Snake(board.List.ToString()),
            FromOutcomeOffer o => ContentLoader.Snake(o.List.ToString()),
            StageOffer => null,
            var o => throw new InvalidOperationException($"{plan.Handle.Name}: the offer {o.GetType().Name} has no binding yet"),
        };
    }

    /// <summary>The message of the exception and of each inner exception: the rules reader puts the cause in an inner one.</summary>
    static string Messages(Exception ex) => ex.InnerException is { } inner ? $"{ex.Message} <- {Messages(inner)}" : ex.Message;

    /// <summary>Reads a generator with these spawners from rules text in memory, with the vanilla reader.</summary>
    /// <remarks>
    /// The document root has TIER_TABLES, as the vanilla root (cosmoteer.rules) has: vanilla spawners that content inherits (the military
    /// station of <see cref="BaseSpawn"/>) read their fame through &amp;/TIER_TABLES.
    /// </remarks>
    static SimulationGenerator ReadGenerator(string node, string spawners) =>
        App.ObjectTextSerializer.ReadFromPath<SimulationGenerator>(
            new OTFile(new StringReader($"TIER_TABLES = &<./Data/modes/career/tier_tables.rules>\n{node}\n{{\n\tSpawners\n\t[\n{spawners}\t]\n}}\n")), node)
            ?? throw new InvalidDataException($"generated rules text: no {node}");

    /// <summary>The pay effects of these steps in a fixed order: step by step, in the order in which the effects and rolls name them.</summary>
    static List<PayPlan> Pays(IReadOnlyList<Step> steps)
    {
        var pays = new List<PayPlan>();
        foreach (var step in steps)
        {
            var seen = new HashSet<Roll>();
            var todo = new Queue<(Effect Effect, Roll? First)>(step.Required.AllEffects.Select(e => (e, (Roll?)null)));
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
    /// The offer group: a group at the root, the offer spawns placed from it, and the mission spawner. A board offer's root is the system
    /// center and its mission spawner is at the nearest station of the offer's kind. An outcome's root and mission spawner are at the
    /// human ship of the player who chose (spec 2626).
    /// </summary>
    static string OfferGroup(MissionPlan plan, bool anyNebula = false, bool stageLog = false)
    {
        var def = plan.Definition;
        var board = def.Offer as BoardOffer;
        // Spec 2628: a Station stage is an offer at the chain's station (the nearest station to the root), with that station's faction.
        bool stageStation = def.Offer is StageOffer && !stageLog;
        var sb = new StringBuilder();
        sb.Append("\t\t{\n\t\t\tType = None\n\t\t\tTags = [hc_group_content]\n\t\t\tSuppressLocationAssertions = true\n");
        // One Conditions block: two blocks would write the same key twice.
        var conditions = new List<string>();
        if (board?.Sector is { } flag) conditions.Add($"RequireSpawnFlags = [{flag.Value}]");
        if (board?.NotIn is { Count: > 0 } notIn) conditions.Add($"ProhibitSpawnFlags = [{string.Join(", ", notIn.Select(f => f.Value))}]");
        if (conditions.Count > 0) sb.Append("\t\t\tConditions { ").Append(string.Join("; ", conditions)).Append(" }\n");
        sb.Append("\t\t\tSubSpawners\n\t\t\t[\n");
        foreach (var spawn in def.Spawns) sb.Append(ContentSpawnText.Write(spawn, SpawnTag, "\t\t\t\t", anyNebula));
        sb.Append("\t\t\t\t{\n\t\t\t\t\tType = Mission\n")
          .Append("\t\t\t\t\tMetatype = ").Append(plan.Metatype).Append('\n')
          .Append(board is not null ? $"\t\t\t\t\tSpawnAt = Tag\n\t\t\t\t\tSpawnAtTag = {{ Mode=Nearest; Tag={ContentLoader.Snake(board.At.ToString())}_station; }}\n"
              : stageStation ? "\t\t\t\t\tSpawnAt = Tag\n\t\t\t\t\tSpawnAtTag = { Mode=Nearest; Tag=station; }\n"
              : "\t\t\t\t\tSpawnAt = Player\n")
          .Append(def.Faction switch
          {
              _ when stageStation => "\t\t\t\t\tFaction = OwnerOfTag\n\t\t\t\t\tFactionTag = &SpawnAtTag\n\t\t\t\t\tOkayIfFactionTagNotFound = true\n",
              NoFaction => "\t\t\t\t\tFaction = None\n",
              // A required owner drops the offer in ContentObjective.Spawner: vanilla keeps a mission whose station has no faction.
              StationFaction when board is not null => "\t\t\t\t\tFaction = OwnerOfTag\n\t\t\t\t\tFactionTag = &SpawnAtTag\n\t\t\t\t\tOkayIfFactionTagNotFound = true\n",
              SpawnFaction f => $"\t\t\t\t\tFaction = OwnerOfTag\n\t\t\t\t\tFactionTag = {Search(f.Spawn)}\n\t\t\t\t\tOkayIfFactionTagNotFound = true\n",
              _ => throw new InvalidOperationException($"{plan.Handle.Name}: no binding for the faction {def.Faction}"),
          })
          // Spec 2633: one content objective, a vanilla Sequential whose children are the items of the step tree's root sequence.
          .Append("\t\t\t\t\tObjectives = [{ Type = HotCargoContent; Content = \"").Append(plan.Handle.FullId).Append("\"; SubObjectives = [")
          .Append(string.Join(", ", (plan.Tree.Root is SequenceNode root ? root.Items : [plan.Tree.Root]).Select(i => Objective(plan, i)))).Append("] }]\n");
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
        CollectPayNode c => ((CollectPayStep)c.Step.Required).Contact is { } contact ? $"{{ Type = ReceiveRewards; ContactShipTag = {Search(contact)} }}" : "{ Type = ReceiveRewards }",
        TrackNode t => $"{{ Type = HotCargoContentSteps; Track = {t.Index} }}",
        VanillaDefeatNode v => DefeatShips(v.Defeat),
        VanillaHandOverNode h => HandOver(plan, h.HandOver),
        VanillaBringNode b => $"{{ Type = DeliverResources; ResourceType = {b.Bring.Resource.Value}; Amount = [{b.Bring.Min}, {b.Bring.Max}]; DeliveryLocationTag = {Search(b.Bring.To)}"
            + (b.Bring.Area is { } area ? $"; SuggestedCollectionAreaTag = {Search(area)}" : "") + " }",
        VanillaProtectNode p => $"{{ Type = ProtectShips; TargetsTag = {{ Tag = {SpawnTag(p.Protect.Target)}; Max = {Math.Max(p.Protect.Target.Required.Count, p.Protect.Target.Required.CountMax)}; LimitToBatch = true }} }}",
        TimeLimitNode l => string.Create(CultureInfo.InvariantCulture, $"{{ Type = TimeLimit; TimeLimit = {(int)l.Seconds / 60}:{(int)l.Seconds % 60:00}; SubObjectives = [{Objective(plan, l.Inner)}] }}"),
        _ => throw new InvalidOperationException($"{plan.Handle.Name}: unknown step node {node.GetType().Name}"),
    };

    /// <summary>
    /// Spec 2632: the hand-over runtime of a content step. Without an item, the content line names the exchange (ContentVanillaLines); the
    /// rules type still asks for a line key.
    /// </summary>
    static string HandOver(MissionPlan plan, HandOverStep h)
    {
        var sb = new StringBuilder("{ Type = HotCargoHandOver; ContactShipTag = ").Append(Search(h.Contact));
        if (h.Item is { } item) sb.Append("; ResourceType = ").Append(item.Value);
        sb.Append("; GiveOnAccept = ").Append(h.GiveOnAccept ? "true" : "false");
        if (h.Page is { } page) sb.Append("; Page = \"").Append(ContentPages.PageId(page, own: plan.Mod == OwnMod)).Append('"');
        if (h.Ship is { } ship) sb.Append("; ShipTag = ").Append(Search(ship));
        if (h.Area is { } area) sb.Append("; ContactAreaTag = ").Append(Search(area));
        if (h.Source is { } source) sb.Append("; SourceShipTag = ").Append(Search(source));
        if (h.Item is null) sb.Append("; LineKey = \"").Append(ContentVanillaLines.Key).Append('"');
        return sb.Append(" }").ToString();
    }

    /// <summary>The rules search for a spawn's object: the world's nearest object with an existing spawn's tag, else the offer's latest.</summary>
    static string Search(Spawn spawn) => spawn.Required is ExistingSpawn e
        ? $"{{ Mode=Nearest; Tag={e.Tag.Value}; }}"
        : $"{{ Mode=Latest; Tag={SpawnTag(spawn)}; }}";

    /// <summary>A vanilla DefeatShips of an offer spawn. Hot Cargo targets do not surrender (vanilla bounties allow it) unless the step says so.</summary>
    static string DefeatShips(DefeatStep d)
    {
        var target = d.Target.Required;
        int max = Math.Max(target.Count, target.CountMax);
        // An existing target is the nearest object with its game tag (the lair station); an offer spawn has its own tag (spec 2617).
        string tag = target is ExistingSpawn e ? e.Tag.Value : SpawnTag(d.Target);
        // The content objective sets the area to the place that the offer resolved (ContentObjective.Spawner).
        string area = d.Area is null ? "" : "; AutoDiscoverTargetArea = true";
        string tier = (d.TierOffset != 0 ? $"; TierOffset = {d.TierOffset.ToString(CultureInfo.InvariantCulture)}" : "") + (d.SumValue ? "; TierCombineMode = ValueSum" : "");
        // Spec 2630: a content line replaces the game's line text (ContentVanillaLines); the game keeps the count, the danger and the area.
        string line = d.LineText is not null ? $"; OverrideDisplayFormatKey = \"{ContentVanillaLines.Key}\"" : "";
        string mode = target is ExistingSpawn ? "Mode = Nearest; " : "";
        // Spec 2617: only the targets of this offer's spawn batch (an existing target is the world's nearest one).
        string batch = target is ExistingSpawn ? "" : "; LimitToBatch = true";
        return $"{{ Type = DefeatShips; TargetsTag = {{ {mode}Tag = {tag}; Max = {max}{batch} }}{area}{tier}{line}; AllowSurrender = {(d.Surrender ? "true" : "false")} }}";
    }

    /// <summary>A spawn that the binding writes as rules text: not an object of the world, not a rules file, not a C# wave.</summary>
    internal static bool WritesRules(Spawn s) => s.Definition is not (null or ExistingSpawn or WaveSpawn or FieldSpawn or MinerSpawn);

    /// <summary>The generator of a spawn that an outcome runs.</summary>
    internal static SimulationGenerator Generator(Spawn spawn)
    {
        if (Generators.TryGetValue(spawn, out var g)) return g;
        g = ReadGenerator(Safe(spawn.FullId!), ContentSpawnText.Write(spawn, SpawnTag, "\t\t"));
        if (g.Spawners is not { Length: > 0 }) throw new InvalidDataException($"{spawn.Name}: the generator has no spawners");
        return Generators[spawn] = g;
    }

    /// <summary>True for the metatype of a content mission.</summary>
    internal static bool IsContent(string metatype) => Plans.Values.Any(p => p.Metatype == metatype);

    internal static string SpawnTag(Spawn spawn) =>
        SpawnTags.TryGetValue(spawn, out var tag) ? tag : throw new InvalidOperationException($"{spawn.Name}: no spawn tag; the spawn is not loaded");


    /// <summary>Spec 2627: a vanilla reward for a pay definition at a tier, with the factor applied.</summary>
    internal static Reward? CreateReward(PayDef pay, VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, Range<int>? tier, Tunables t, ID<Cosmoteer.Factions.FactionRules>? faction)
    {
        // The factor is a tunable: one reward spawner for each pay and factor.
        float factor = pay switch { FamePay f => f.Factor(t), MoneyPay m => m.Factor(t), _ => 0f };
        if (!RewardSpawners.TryGetValue((pay, factor), out var spawner))
        {
            string body = pay switch
            {
                MoneyPay mp => $"{{ Type = Money; MoneyPerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardMoneyPerTier; MoneyPerTierMultiplier = {ContentSpawnText.Num(factor)}; RoundToMultiple = {mp.Round.ToString(CultureInfo.InvariantCulture)} }}",
                EscortCoverPay => "{ Type = HotCargoEscortCover }",
                ReputationPay r => $"{{ Type = Reputation; ReputationPerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardReputationPerTier; ReputationPerTierMultiplier = {ContentSpawnText.Num(r.Factor)} }}",
                FamePay => $"{{ Type = Fame; FamePerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardFamePerTier; MaxFamePerHighTier = &<./Data/modes/career/tier_tables.rules>/StandardMaxFamePerTier; FamePerTierMultiplier = {ContentSpawnText.Num(factor)} }}",
                _ => throw new InvalidOperationException($"unknown pay {pay.GetType().Name}"),
            };
            spawner = App.ObjectTextSerializer.ReadFromPath<RewardSpawner>(new OTFile(new StringReader($"Pay {body}\n")), "Pay")
                ?? throw new InvalidDataException($"generated pay rules: no Pay in {body}");
            RewardSpawners[(pay, factor)] = spawner;
        }
        return spawner.CreateReward(mission, rand, objects, loc, tier, faction);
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
                if (plan.Definition.Offer is not BoardOffer { Roll: BoardRoll.SystemGenerate } board || plan.Generator is null) continue;
                // Spec 2626: a sector flag limits the offer to sector types with that spawn flag; the draw only happens there.
                if (board.Sector is { } flag && !__instance.GetSpawnFlags().Contains(new ID<SimSpawner.SpawnFlag>(flag.Value))) continue;
                if (board.NotIn.Any(f => __instance.GetSpawnFlags().Contains(new ID<SimSpawner.SpawnFlag>(f.Value)))) continue;
                var rand = new FastRand(__instance.MapNodeData.RandomSeed ^ ContentRuntimeModel.StableHash(plan.Handle.FullId!));
                if (rand.Single() >= (AlwaysOffer ? 1f : board.Chance(t))) continue;
                SpawnOffer(sim, plan, rand, default);
                Log.Info($"content offer spawned: {plan.Handle.FullId}");
            }
        });
    }

    /// <summary>
    /// Spec 85, 2626: Offers.StationVisit. Each station-visit offer rolls in its own stream from the system seed and the mission ID, and
    /// spawns its offer group from the station. Sim.Rand does not move.
    /// </summary>
    static void StationVisit(Run run, SimRoot sim, Cosmoteer.Ships.Ship station, bool always)
    {
        var seed = ((CareerSimModeManager)sim.Mode).MapNodeData.RandomSeed;
        foreach (var plan in Plans.Values.OrderBy(p => p.Handle.FullId, StringComparer.Ordinal))
        {
            if (plan.Definition.Offer is not BoardOffer { Roll: BoardRoll.StationVisit } board || plan.Generator is null) continue;
            var rand = new FastRand(seed ^ ContentRuntimeModel.StableHash(plan.Handle.FullId!) ^ StationVisitSalt);
            float roll = rand.Single(), chance = always || AlwaysOffer ? 1f : board.Chance(run.T);
            if (roll >= chance)
            {
                Log.Info($"content offer {plan.Handle.FullId}: station visit roll {roll:0.00} >= chance {chance:0.00}, no offer");
                continue;
            }
            SpawnOffer(sim, plan, rand, station.DetWorldCenter);
            Log.Info($"content offer spawned at {station.Metadata.PlainShipName} (station visit): {plan.Handle.FullId}");
        }
    }

    /// <summary>Salt of the station-visit stream, so it differs from the stream of a board offer with the same ID.</summary>
    const ulong StationVisitSalt = 0x5649_5349_54UL;

    /// <summary>Tests (ms_always): every board offer spawns in each system that generates from now on, for the rest of the test.</summary>
    internal static bool AlwaysOffer; // static-state: session-scoped autotest toggle that persists across save/load (content-pass)

    /// <summary>
    /// Spawns a mission's offer group at a root location and returns the objective of its mission; null when the offer dropped. Sim.Rand
    /// gets its state back after (spec 2626). Tests: with anyNebula, the spawns ignore their nebula rules (a start system has no storm).
    /// </summary>
    internal static ContentObjective? SpawnOffer(SimRoot sim, MissionPlan plan, Rand rand, Vector2 root, bool anyNebula = false)
    {
        ContentObjective.LastCreated = null;
        var generator = anyNebula ? ReadGenerator(Safe(plan.Handle.FullId!) + "_any_nebula", OfferGroup(plan, anyNebula: true)) : plan.Generator!;
        var mode = (CareerSimModeManager)sim.Mode;
        sim.Rand.GetState(out ulong a, out ulong b);
        try
        {
            var parentTree = new List<SimSpawner.SpawnedObject> { new(root) };
            uint batch = 0, fleet = 0;
            foreach (var g in generator.Spawners.OfType<SimObjectSpawner>())
                g.Spawn(sim, rand, parentTree, 0, ref batch, ref fleet, loadInstantly: true, [], Missions.MissionArea.ExistingSpawnTags(sim), mode.GetSpawnFlags(), 0f);
        }
        finally
        {
            sim.Rand.SetState(a, b);
        }
        return ContentObjective.LastCreated is { } objective && objective.Content == plan.Handle.FullId ? objective : null;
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
