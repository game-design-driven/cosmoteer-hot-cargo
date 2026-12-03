using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Ships.Parts.Resources;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Stasis;
using Cosmoteer.Localization;
using Halfling;
using Halfling.Geometry;
using Halfling.ObjectText;
using Halfling.Serialization;
using HotCargo.Core;
using HotCargo.Tech;

namespace HotCargo.Events;

/// <summary>One loot outcome of a hulk kind (spec 1124). Weights: Weight + WeightPerHeat × heat.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class HulkLootRules
{
    [Serialize(Optional = true)] public float Weight = 1f;
    [Serialize(Optional = true)] public float WeightPerHeat;
    /// <summary>Cargo that goes into the hulk's storage.</summary>
    [Serialize(Optional = true)] public ResourceAmount[] Cargo = [];
    /// <summary>The message when the hold breaks open. {0} = the hulk's name.</summary>
    [Serialize] public string Text = "";
    /// <summary>Spec 1126: when the hold breaks open, player ships within Events.HulkBlastRadius lose this fraction of max health on their nearest parts.</summary>
    [Serialize(Optional = true)] public float Blast;
    /// <summary>
    /// Spec 1127: cargo of this resource worth Value standard missions of money at the sector tier (with the mission money factors), at
    /// its buy price. It follows the tier like mission pay, where Cargo amounts grow in a straight line.
    /// </summary>
    [Serialize(Optional = true)] public string ValueCargo = "";
    [Serialize(Optional = true)] public float Value;

    /// <summary>The cargo at this tier: Cargo, then ValueCargo. moneyPerStd: one standard mission's money with the mission factors.</summary>
    internal List<(ID<ResourceRules> Id, int Amount)> CargoAt(int tier, float moneyPerStd)
    {
        var list = Cargo.Select(c => (new ID<ResourceRules>(c.ID), c.At(tier))).ToList();
        if (Value > 0) list.Add((new ID<ResourceRules>(ValueCargo), EventModel.UnitsWorth(Value * moneyPerStd, new ID<ResourceRules>(ValueCargo).GetResourceRules().BuyPrice)));
        return list;
    }

    internal IEnumerable<string> CargoIds => Cargo.Select(c => c.ID).Concat(Value > 0 ? [ValueCargo] : []);
}

/// <summary>A kind of hulk (spec 1124): Abandoned Ship, Cold Hulk, the signal wrecks (spec 2353) and the stash cache (spec 973).</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class HulkKindRules
{
    [Serialize] public string ID = "";
    [Serialize(Optional = true)] public float Weight = 1f;
    /// <summary>Hulks of this kind per run. 0: no limit.</summary>
    [Serialize(Optional = true)] public int MaxPerRun;
    /// <summary>The approach message. {0} = the hulk's name.</summary>
    [Serialize] public string Text = "";
    [Serialize] public HulkLootRules[] Loot = [];
    /// <summary>
    /// Spec 2353, 973: the ID of the content spawn that makes a story wreck of this kind (a signal wreck, the stash cache). Exactly one of its ships has the label
    /// "abandoned": the hulk. Vanilla abandoned ships never roll a kind with a Spawn.
    /// </summary>
    [Serialize(Optional = true)] public string Spawn = "";
}

[ReflectiveSerialization(Explicit = true)]
sealed class HulkFile
{
    [Serialize] public HulkKindRules[] Hulks = [];
}

/// <summary>One part of a hulk's hold. A destroyed part leaves structure on its cell, so the part ID tells the two apart.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class HoldPart
{
    [Serialize] public IntVector2 Cell;
    [Serialize] public string Part = "";
}

/// <summary>The rolled loot of one hulk, saved in EventsState.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class HulkState
{
    [Serialize] public string Kind = "";
    [Serialize] public int Loot;
    /// <summary>The cells of the hold: the parts that got loot, or the cargo storage parts when the loot is nothing. One lost: the hold broke open.</summary>
    [Serialize] public List<HoldPart> Hold = [];
    [Serialize(Optional = true)] public bool Messaged;
}

/// <summary>
/// Spec 1124 to 1126: vanilla abandoned ships carry real loot, rolled when they first show up live. The players see it when they
/// wreck or salvage the hulk. Content: mod/events/hulks.rules.
/// </summary>
public static class Hulks
{
    public static string RulesPath => Path.Combine(Mod.ModRoot, "events", "hulks.rules");
    static HulkKindRules[]? _kinds;

    /// <summary>Test only (ev_hulk_force): the next stocked hulk gets this kind and loot index, and the loot chance is skipped. Set on every machine in co-op.</summary>
    internal static (string Kind, int Loot)? Forced;

    /// <summary>All hulk kinds in file order. Loads and validates on first use; a content error throws.</summary>
    public static IReadOnlyList<HulkKindRules> Kinds => _kinds ??= Load();

    static HulkKindRules[] Load()
    {
        var file = App.ObjectTextSerializer.Read<HulkFile>(new OTFile(RulesPath)) ?? throw new InvalidDataException($"{RulesPath} is empty");
        if (file.Hulks.Length == 0) throw new InvalidDataException($"{RulesPath} has no hulks");
        if (file.Hulks.Select(k => k.ID).Distinct().Count() != file.Hulks.Length) throw new InvalidDataException($"{RulesPath}: two hulks with one ID");
        foreach (var k in file.Hulks)
        {
            string at = $"{RulesPath} {k.ID}";
            if (k.ID.Length == 0 || k.Text.Length == 0) throw new InvalidDataException($"{at}: a hulk needs an ID and a Text");
            if (k.Weight < 0 || k.MaxPerRun < 0 || k.Loot.Length == 0) throw new InvalidDataException($"{at}: Weight and MaxPerRun must be 0 or more, and Loot must not be empty");
            // The Content load checks that Spawn names a content spawn: the content reads the hulk IDs before it binds its spawns.
            foreach (var l in k.Loot)
            {
                if (l.Weight < 0 || l.WeightPerHeat < 0 || l.Text.Length == 0) throw new InvalidDataException($"{at}: loot needs a Text and weights of 0 or more");
                if (l.Blast is < 0 or > 1) throw new InvalidDataException($"{at}: Blast must be 0 to 1");
                foreach (var c in l.Cargo)
                    if (GameApp.Rules.Resources.All(r => r.ID.ToString() != c.ID) || c.Amount <= 0) throw new InvalidDataException($"{at}: cargo '{c.ID}' is not a resource or has no amount");
                if (l.Value < 0 || l.Value > 0 && GameApp.Rules.Resources.All(r => r.ID.ToString() != l.ValueCargo))
                    throw new InvalidDataException($"{at}: Value must be 0 or more, and ValueCargo '{l.ValueCargo}' must be a resource");
            }
        }
        return file.Hulks;
    }

    public static HulkKindRules Kind(string id) => Kinds.FirstOrDefault(k => k.ID == id) ?? throw new InvalidDataException($"no hulk '{id}' in {RulesPath}");

    /// <summary>True when the part holds a unit of one of the resources, in cargo tiles or in a tank (any simple storage).</summary>
    static bool Holds(Part part, IReadOnlyCollection<ID<ResourceRules>> ids) =>
        FlexResourceGrid.GetAllOnPart(part).SelectMany(g => g).Any(t => t.HasResources && ids.Contains(t.ResourceType!.Value))
        || part.Components.OfType<ISimpleResourceStorage>().Any(c => c.Resources > 0 && ids.Contains(c.ResourceType));

    /// <summary>The hold of a freshly stocked hulk (HulkState.Hold), by part location.</summary>
    static List<HoldPart> HoldOf(Ship hulk, HulkLootRules loot)
    {
        var ids = loot.CargoIds.Select(c => new ID<ResourceRules>(c)).ToHashSet();
        var parts = ids.Count > 0 ? hulk.Parts.Where(p => Holds(p, ids)) : hulk.Parts.Where(p => FlexResourceGrid.GetAllOnPart(p).Any());
        return [.. parts.OrderBy(p => p.Location.Y).ThenBy(p => p.Location.X).Select(p => new HoldPart { Cell = p.Location, Part = p.Rules.ID.ToString() })];
    }

    /// <summary>True when a part of the hold is destroyed or gone.</summary>
    static bool HoldBroken(Ship hulk, HulkState h) =>
        h.Hold.Any(x => hulk.Parts[x.Cell] is not { } p || p.Location != x.Cell || p.IsDestroyed || p.Rules.ID.ToString() != x.Part);

    static IEnumerable<FlexResourceGrid.ResourceTile> Tiles(Ship ship) => FlexResourceGrid.GetAllOnShip(ship).SelectMany(g => g);

    /// <summary>
    /// Sim logic, once per hulk. With chance HulkLootChance it rolls a kind and a loot outcome (sim random generator), clears the
    /// vanilla cargo and puts the loot cargo into the storage. Else the hulk keeps its vanilla cargo and stays quiet.
    /// A signal wreck (spec 2353) gets its kind without the rolls for the chance and the kind.
    /// </summary>
    internal static void Stock(Run run, SimRoot sim, Ship hulk, HulkKindRules? signalKind = null)
    {
        var s = run.State.Events;
        var forced = Forced;
        Forced = null;
        if (forced is { } fk && signalKind is not null && fk.Kind != signalKind.ID) throw new InvalidOperationException($"forced hulk kind '{fk.Kind}', but the signal wreck is '{signalKind.ID}'");
        var kinds = Kinds;
        int kindIndex;
        if (signalKind is not null) kindIndex = kinds.ToList().IndexOf(signalKind);
        else
        {
            float chanceRoll = sim.Rand.Single();
            if (forced is null && chanceRoll >= run.T.Events.HulkLootChance) return;
            kindIndex = forced is { } f ? kinds.ToList().FindIndex(k => k.ID == f.Kind)
                : EventModel.PickWeighted(kinds.Select(k => k.Spawn.Length > 0 || k.MaxPerRun > 0 && s.HulkKinds.GetValueOrDefault(k.ID) >= k.MaxPerRun ? 0f : k.Weight).ToList(), sim.Rand.Single());
        }
        if (kindIndex < 0)
        {
            if (forced is not null) throw new InvalidOperationException($"no hulk kind '{forced.Value.Kind}'");
            return;
        }
        var kind = kinds[kindIndex];
        var weights = kind.Loot.Select(l => EventModel.EffectiveWeight(l.Weight, l.WeightPerHeat, 0f, run.State.Heat, 0)).ToList();
        int loot = forced?.Loot ?? EventModel.PickWeighted(weights, sim.Rand.Single());
        if (loot < 0 || loot >= kind.Loot.Length) throw new InvalidOperationException($"hulk {kind.ID}: loot {loot} of {kind.Loot.Length}");

        foreach (var tile in Tiles(hulk).Where(t => t.HasResources && t.PreferredResourceType.Confirmed is null)) tile.ClearResources();
        var cargo = kind.Loot[loot].CargoAt(run.CurrentTier, GameData.StandardMissionMoney(run.CurrentTier) * Journey.RewardScalePatch.MoneyFactor(run.Mode.EconDifficulty));
        // Spec 2354: the story of a signal wreck puts its loot in that ship, so a hull without storage gets a bay.
        if (signalKind is not null)
            foreach (var (id, _) in cargo) EnsureHold(hulk, id);
        var placed = new List<string>();
        int total = 0;
        foreach (var (id, want) in cargo)
        {
            int done = Fill(hulk, id, want);
            // Cargo that the cargo tiles do not take goes where the game puts it: tanks (hyperium in a hyperdrive) and other storage.
            if (done < want) done += hulk.Resources.AddResources(id, want - done, excludeConstructionSinks: true);
            placed.Add($"{id} {done}/{want}");
            total += done;
        }
        // A hull with no room for any of the cargo gets no loot and no messages, so a message never promises cargo that is not there.
        // Its vanilla cargo is already gone. Limit: rare (a hulk without storage or tanks); revisit if playtests find empty hulks often.
        if (total == 0 && cargo.Count > 0)
        {
            Log.Info($"hulk {hulk.Metadata.PlainShipName}: {kind.ID} loot {loot + 1} has no room ({string.Join(", ", placed)}); no loot");
            return;
        }
        // The vanilla stasis spawner rolls new trade cargo when the hulk comes back from stasis, unless it remembers the cargo.
        if (hulk.SpecialStasisHandler is StasisShipSpawner.StasisHandler h) h.OriginalSpawner.RememberResourcesAndCrew = true;
        s.HulkKinds[kind.ID] = s.HulkKinds.GetValueOrDefault(kind.ID) + 1;
        s.Hulks[hulk.UniqueID] = new HulkState { Kind = kind.ID, Loot = loot, Hold = HoldOf(hulk, kind.Loot[loot]) };
        Log.Info($"hulk {hulk.Metadata.PlainShipName}: {kind.ID} loot {loot + 1} (heat {run.State.Heat:0}); cargo {string.Join(", ", placed)}; hold {s.Hulks[hulk.UniqueID].Hold.Count} parts");
    }

    /// <summary>
    /// Spec 2353: sim logic, from the Signal trigger. Spawns the kind's Spawn generator at the signal and records its hulk with the kind.
    /// The hulk gets its loot when it first shows up live (Check): a spawn can go into stasis when the fleet just arrived.
    /// Limit: the wreck spawns at the signal without a check for a player ship there. The trigger fires SignalTriggerDistance (900) out,
    /// so a ship that arrives is clear of it. Revisit if a wreck ever spawns into a ship (a jump in next to a signal).
    /// </summary>
    internal static void SpawnSignalWreck(Run run, SimRoot sim, HulkKindRules kind, Vector2 at)
    {
        if (kind.Spawn.Length == 0) throw new InvalidOperationException($"hulk kind {kind.ID} has no Spawn");
        var before = AbandonedIds(sim).ToHashSet();
        EventLibrary.Spawn(kind.Spawn).Generate(sim, sim.Rand, loadInstantly: true, rootLoc: at, addExistingSpawnTags: true);
        var spawned = AbandonedIds(sim).Where(id => !before.Contains(id)).ToList();
        if (spawned.Count != 1) throw new InvalidDataException($"spawn {kind.Spawn} made {spawned.Count} ships with the label {Abandoned.Label}, not 1");
        run.State.Events.SignalWrecks[spawned[0]] = kind.ID;
        Log.Info($"signal wreck {kind.ID}: ship {spawned[0]} at {at}{(sim.Ships[spawned[0]] is null ? " (in stasis)" : "")}");
    }

    /// <summary>Ships with the label "abandoned", live or in stasis.</summary>
    static IEnumerable<ObjectID> AbandonedIds(SimRoot sim) =>
        sim.Ships.Where(sh => sh.HasLabel(Abandoned.Label)).Select(sh => sh.UniqueID)
            .Concat(sim.Stasis.OfType<StasisShipSpawner>().Where(st => st.Labels?.Contains(Abandoned.Label) == true).Select(st => st.ReservedObjectID));

    /// <summary>
    /// Spec 1107, 2354: a story ship that must hold an item, such as a dead hunter with its recorder. Combat hulls often have no storage.
    /// When no storage tile of the ship takes the item, the smallest storage part of the ship's rules goes onto its hull
    /// (StartingVault.PlaceOutside, no crew path: a wreck has no crew), and its stasis spawner keeps the changed ship.
    /// Sim logic, on a live ship. Returns the cell of the new bay, or null when the ship had room.
    /// </summary>
    internal static IntVector2? EnsureHold(Ship ship, ID<ResourceRules> item)
    {
        if (Tiles(ship).Any(t => ItemActions.Takes(t, item))) return null;
        var bay = ship.Rules.Parts.Where(p => p.ID != Vaults.VaultId && p.Components.OfType<FlexResourceGridRules>().Any())
            .OrderBy(p => p.Size.X * p.Size.Y).ThenBy(p => p.ID.ToString(), StringComparer.Ordinal).FirstOrDefault()
            ?? throw new InvalidOperationException($"ship rules {ship.Rules.ID} have no storage part for {item}");
        var at = StartingVault.PlaceOutside(ship, bay, requireCrewPath: false);
        // Without it, the ship comes back from stasis as its vanilla design, without the bay and its item.
        if (ship.SpecialStasisHandler is StasisShipSpawner.StasisHandler h) h.OriginalSpawner.RememberPhysicalState = true;
        Log.Info($"hold: {bay.ID} built onto {ship.Metadata.PlainShipName} at {at} for {item}");
        return at;
    }

    /// <summary>Puts units into storage tiles that take the resource, in tile order. Returns the units placed; the rest does not fit.</summary>
    static int Fill(Ship ship, ID<ResourceRules> id, int amount)
    {
        int left = amount, max = id.GetResourceRules().MaxStackSize;
        foreach (var tile in Tiles(ship))
        {
            if (left == 0) break;
            if (!ItemActions.Takes(tile, id)) continue;
            int have = tile.HasResources ? tile.Resources : 0, n = Math.Min(max - have, left);
            if (n <= 0) continue;
            tile.SetResources(have + n, id);
            left -= n;
        }
        return amount - left;
    }

    /// <summary>Sim tick, twice a game second: new hulks get their roll, an approach shows the kind's message, a broken hold its outcome.</summary>
    internal static void Check(Run run, SimRoot sim)
    {
        var s = run.State.Events;
        var t = run.T.Events;
        var players = sim.Ships.HumanPlayerSignificantShips.ToList();
        foreach (var hulk in sim.Ships.Where(sh => sh.HasLabel(Abandoned.Label) && !sh.HasTag(Abandoned.RelicTag)).OrderBy(sh => sh.UniqueID).ToList())
        {
            if (s.AbandonedSeen.Add(hulk.UniqueID)) Stock(run, sim, hulk, s.SignalWrecks.Remove(hulk.UniqueID, out var signal) ? Kind(signal) : null);
            if (!s.Hulks.TryGetValue(hulk.UniqueID, out var h)) continue;
            var kind = Kind(h.Kind);
            if (!h.Messaged && players.Count > 0 && players.Min(p => Distance(p, hulk)) <= t.AbandonedTriggerDistance)
            {
                h.Messaged = true;
                Say(run.Game, string.Format(kind.Text, hulk.Metadata.XmlShipName));
            }
            if (HoldBroken(hulk, h)) Reveal(run, sim, hulk, h);
        }
        // A hulk that left the sim and is not in stasis is gone: its hold broke open somewhere.
        foreach (var id in s.Hulks.Keys.Where(id => sim.Ships[id] is null && !sim.Stasis.Any(st => st.ReservedObjectID == id)).OrderBy(id => id).ToList())
            Reveal(run, sim, null, s.Hulks[id], id);
    }

    static float Distance(Ship a, Ship b) => a.DetWorldBoundingCircle.DistanceTo(b.DetWorldBoundingCircle);

    /// <summary>The outcome message, once per hulk, and the blast. A hulk that is gone gets the message without the blast.</summary>
    static void Reveal(Run run, SimRoot sim, Ship? hulk, HulkState h, ObjectID? goneId = null)
    {
        var s = run.State.Events;
        s.Hulks.Remove(hulk?.UniqueID ?? goneId ?? throw new ArgumentNullException(nameof(goneId)));
        var loot = Kind(h.Kind).Loot[h.Loot];
        string name = hulk?.Metadata.XmlShipName ?? Strings.GetText("HotCargoEvents/HulkGone");
        string text = string.Format(loot.Text, name);
        int hit = hulk is not null && loot.Blast > 0 ? Blast(sim, hulk, loot.Blast, run.T.Events.HulkBlastRadius) : 0;
        if (hit > 0) text += " " + EventText.HullDamage(hit);
        Log.Info($"hulk {hulk?.Metadata.PlainShipName ?? "(gone)"}: {h.Kind} loot {h.Loot + 1} revealed, blast hit {hit} parts");
        Say(run.Game, text);
    }

    /// <summary>
    /// Spec 1126: each player ship whose hull is within radius of the hulk loses fraction × max health on its BlastParts parts nearest to
    /// the hulk. Parts keep 1 health; vaults are skipped. No random: the order is distance, then location.
    /// </summary>
    static int Blast(SimRoot sim, Ship hulk, float fraction, float radius)
    {
        const int BlastParts = 6;
        int hits = 0;
        foreach (var ship in Vaults.HumanShips(sim).Where(sh => Distance(sh, hulk) <= radius).OrderBy(sh => sh.UniqueID))
        {
            var local = ship.DetTransformPointFromWorld(hulk.DetWorldCenter);
            foreach (var part in ship.Parts.Where(p => p.Rules.ID != Vaults.VaultId && p.Health > 1)
                .OrderBy(p => new Halfling.Geometry.Vector2(p.Rect.X + p.Rect.Width / 2f, p.Rect.Y + p.Rect.Height / 2f).DistanceSquaredTo(local)).ThenBy(p => p.Location.Y).ThenBy(p => p.Location.X).Take(BlastParts).ToList())
            {
                part.Health = Math.Max(1, part.Health - (int)(fraction * part.Rules.MaxHealth));
                hits++;
            }
        }
        return hits;
    }

    /// <summary>UI only: every machine shows the same line in the center and in the chat.</summary>
    static void Say(GameRoot game, string xml)
    {
        Ux.UxKit.CenterText(game, xml);
        Ux.UxKit.ChatLine(game, xml);
    }
}
