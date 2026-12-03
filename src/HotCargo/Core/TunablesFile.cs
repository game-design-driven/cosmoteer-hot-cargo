using System.Security.Cryptography;
using Halfling;
using Halfling.ObjectText;

namespace HotCargo.Core;

/// <summary>
/// Reads tunables.rules and notices when it changes.
/// Polls the file time once per second. A file watcher is not needed at this rate.
/// </summary>
public static class TunablesFile
{
    static DateTime _lastWrite;
    static DateTime _nextPoll;
    static bool _useUserPath;

    static string ModFilePath => Path.Combine(Mod.ModRoot, "tunables.rules");
    static string UserFilePath => Path.Combine((string)Cosmoteer.Paths.RootSavePath, "HotCargo", "tunables.rules");

    public static string FilePath => _useUserPath || File.Exists(UserFilePath) ? UserFilePath : ModFilePath;

    /// <summary>Error text of the last failed read, or null after a good read.</summary>
    public static string? LastError { get; private set; }

    /// <summary>
    /// The tunables of a new game before its run starts (the galaxy and the first system generate before Run.Start): this
    /// machine's file in single player, the defaults in co-op, like Run.Start. Each co-op machine builds the new game itself,
    /// and the host's file arrives only after the start (TunablesInput), so every machine must use the same values here.
    /// </summary>
    public static Tunables ForNewGame(Cosmoteer.Game.GameRoot game) =>
        game.NetManager.IsMultiplayer ? new Tunables() : Read()?.Values ?? new Tunables();

    /// <summary>Valid tunables, their short hash and the file bytes that they come from (the multiplayer input sends the bytes).</summary>
    public sealed record Loaded(Tunables Values, string Hash, byte[] Bytes);

    /// <summary>
    /// Reads the file. Returns null and sets LastError when the file is missing or invalid.
    /// A bad file is a player input error, not a mod bug: it logs as INFO, and the overlay shows LastError (spec 53).
    /// </summary>
    public static Loaded? Read()
    {
        try
        {
            if (!File.Exists(FilePath)) throw new FileNotFoundException("tunables.rules not found", FilePath);
            _lastWrite = File.GetLastWriteTimeUtc(FilePath);
            var loaded = Parse(File.ReadAllBytes(FilePath));
            LastError = null;
            return loaded;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            Log.Info($"tunables rejected: {ex.Message}");
            return null;
        }
    }

    /// <summary>Writes the file atomically and records its time, falling back to the writable save folder if Mod.ModRoot is read-only.</summary>
    public static void Write(byte[] bytes)
    {
        string path = FilePath;
        try
        {
            WriteAtomic(path, bytes);
        }
        catch (UnauthorizedAccessException) when (path != UserFilePath)
        {
            _useUserPath = true;
            path = UserFilePath;
            WriteAtomic(path, bytes);
            Log.Info($"tunables: mod folder is read-only; wrote overrides to {path}");
        }
        _lastWrite = File.GetLastWriteTimeUtc(path);
        LastError = null;
    }

    static void WriteAtomic(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = $"{path}.{Environment.ProcessId}.tmp";
        File.WriteAllBytes(tmp, bytes);
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Parses and validates the content of a tunables file. Throws when it is invalid.</summary>
    public static Loaded Parse(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var values = App.ObjectTextSerializer.Read<Tunables>(new OTFile(stream))
            ?? throw new InvalidDataException("tunables.rules is empty");
        Validate(values);
        return new Loaded(values, Convert.ToHexString(SHA256.HashData(bytes))[..8], bytes);
    }

    /// <summary>Counts the file as read without reading it, so only a later write counts as a change.</summary>
    public static void MarkSeen() => _lastWrite = File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : default;

    /// <summary>True once per changed file write. Call once per frame.</summary>
    /// <summary>The next ChangedSinceLastRead checks the file at once. For autotests: the headless sim runs faster than the real-time poll.</summary>
    internal static void PollNow() => _nextPoll = DateTime.MinValue;

    public static bool ChangedSinceLastRead()
    {
        if (DateTime.UtcNow < _nextPoll) return false; // determinism: host file poll rate limit; changes reach sim via MPInput
        _nextPoll = DateTime.UtcNow.AddSeconds(1); // determinism: host file poll rate limit; changes reach sim via MPInput
        return File.Exists(FilePath) && File.GetLastWriteTimeUtc(FilePath) != _lastWrite;
    }

    /// <summary>Rejects values that would break sim logic later, so that the last valid values stay in effect (spec 53).</summary>
    public static void Validate(Tunables t)
    {
        static void Require(bool ok, string what) { if (!ok) throw new InvalidDataException(what); }
        var stages = t.Heat.Stages.Select(s => s.Name).ToList();
        Require(t.Heat.HeatMultiplierByUnits.Length > 0, "Heat.HeatMultiplierByUnits must not be empty");
        for (int i = 1; i < t.Heat.Stages.Length; i++)
            Require(t.Heat.Stages[i].Heat >= t.Heat.Stages[i - 1].Heat, "Heat.Stages must be ordered by Heat");
        Require(t.Heat.HeatCarryOverFraction is >= 0 and <= 1, "Heat.HeatCarryOverFraction must be 0 to 1");
        Require(t.Ux.CommsMaxScreenShare is >= 0.2f and <= 1, "Ux.CommsMaxScreenShare must be 0.2 to 1");
        foreach (string name in stages)
            Require(t.Hunters.Stages.Any(r => r.Name == name), $"Hunters.Stages has no response for heat stage '{name}'");
        foreach (var r in t.Hunters.Stages)
            Require(stages.Contains(r.Name), $"Hunters.Stages names '{r.Name}', which is not a Heat.Stages name");
        Require(t.Hunters.SpawnDistanceMin > 0 && t.Hunters.SpawnDistanceMax >= t.Hunters.SpawnDistanceMin, "Hunters.SpawnDistanceMin must be above 0 and at most SpawnDistanceMax");
        t.Hunters.Validate(Require);
        t.Tactics.Validate(Require, Cosmoteer.GameApp.Assets?.Rules is null ? null : static n => Cosmoteer.GameApp.Rules.TryGetNebulaTypeRules(new(n), out _));
        t.Diplomacy.Validate(Require);
        foreach (var tactic in Enum.GetValues<Tactics.Tactic>())
        {
            string min = Tactics.TacticGate.Settings(t.Tactics, tactic).MinStage;
            Require(min.Length == 0 || stages.Contains(min), $"Tactics.{tactic}MinStage '{min}' is not a Heat.Stages name");
        }
        Require(t.Tech.TechShipFraction > 0, "Tech.TechShipFraction must be above 0");
        Require(t.Tech.TechShipFractionPerGameHour >= 0 && t.Tech.TechShipFractionPer100Notoriety >= 0, "Tech value growth must not be negative: the value only goes up (spec 19)");
        Require(t.Tech.BuyBackFactor >= 1, "Tech.BuyBackFactor must be 1 or more, or players can sell and buy back for profit");
        var c = t.Contracts;
        Require(c.FeeMin >= 0 && c.FeeMax >= c.FeeMin, "Contracts.FeeMin must be 0 or more and at most FeeMax");
        Require(c.InformantChanceMin >= 0 && c.InformantChanceMax >= c.InformantChanceMin && c.InformantChanceMax <= 1, "Contracts.InformantChanceMin/Max must be 0 to 1, min at most max");
        Require(c.InformantDelayMin >= 0 && c.InformantDelayMax >= c.InformantDelayMin, "Contracts.InformantDelayMin must be 0 or more and at most InformantDelayMax");
        Require(c.MoneyRoundTo >= 1, "Contracts.MoneyRoundTo must be 1 or more");
        Require(c.Metatypes.All(m => m.Metatype.Length > 0), "Contracts.Metatypes entries need a Metatype");
        Require(t.Journey.RunSectorCount is >= 2 and <= 20, "Journey.RunSectorCount must be 2 to 20 (the start and the Buyer are 2 steps)");
        Require(t.Journey.RewardScale > 0 && t.Journey.TechCostScale >= 0, "Journey.RewardScale must be above 0 and Journey.TechCostScale must not be negative");
        Require(t.Journey.MissionMoneyScale > 0, "Journey.MissionMoneyScale must be above 0");
        Require(t.Balance.StationFuelPerMillion >= 0 && t.Balance.StationFuelMinimum >= 0, "Balance.StationFuelPerMillion and StationFuelMinimum must not be negative");
        var b = t.Balance;
        Require(b.FuelPrice >= 1 && b.FuelStackSize >= 1, "Balance.FuelPrice and FuelStackSize must be 1 or more");
        Require(b.BuildStackSize >= 1, "Balance.BuildStackSize must be 1 or more");
        Require(b.BuildStackResources.All(r => !string.IsNullOrWhiteSpace(r)), "Balance.BuildStackResources must not hold an empty name");
        Require(b.MapJumpFuelCostPerMassDistance >= 0 && b.LocalJumpFuelCostPerMassDistance >= 0, "Balance jump fuel costs must not be negative");
        Require(b.StationFuelTypedMin is >= 0 and <= 1 && b.StationFuelTypedMax >= b.StationFuelTypedMin && b.StationFuelTypedMax <= 1
            && b.StationFuelUntypedMin is >= 0 and <= 1 && b.StationFuelUntypedMax >= b.StationFuelUntypedMin && b.StationFuelUntypedMax <= 1,
            "Balance.StationFuel shares must be 0 to 1, min at most max");
        Require(t.Journey.FinalSectorTier is >= 2 and <= 16, "Journey.FinalSectorTier must be 2 to 16 (systems span 2 tiers more; the tier tables end at 18)");
        Require(t.Worlds.SystemTypeWeights.All(w => w.Type.Length > 0 && w.Weight >= 0) && t.Worlds.SystemTypeWeights.Any(w => w.Weight > 0),
            "Worlds.SystemTypeWeights entries need a Type and a weight of 0 or more, and one weight above 0");
        Require(t.Worlds.ClosePassDeadlineSeconds > 0f && t.Worlds.ClosePassRunLength > 0f && t.Worlds.ClosePassRunSeconds > 0f && t.Worlds.ClosePassRunFactorPerHullTier >= 1f && t.Worlds.ClosePassFreighters >= 1 && t.Worlds.ClosePassEscorts >= 0
                && t.Worlds.ClosePassFreighterTags.Length > 0 && t.Worlds.ClosePassEscortTags.Length > 0,
            "Worlds.ClosePass: the deadline, run length and run seconds must be above 0, the hull tier factor at least 1, at least 1 freighter, escorts not negative, the tags not empty");
        Require(t.Chains.MaxNewChainsPerSystem >= 0, "Chains.MaxNewChainsPerSystem must not be negative");
        Missions.MissionTunables.Validate(t.Missions);
        Missions.Mechanics.MechanicsTunables.Validate(t.Mechanics);
        // Level IDs are checked once the game rules exist; the boot-time check of the defaults runs before that.
        t.RunModes.Validate(Require, Cosmoteer.GameApp.Assets?.Rules is null ? null : RunModes.Difficulty.IsVanillaLevel);
        t.Factions.Validate(Require);
        t.Relays.Validate(Require);
        Require(t.Autonomy.MineReach is > 0f and <= 1f && t.Autonomy.MineDistance >= 0f, "Autonomy.MineReach must be above 0 and at most 1, MineDistance not negative");
        t.Debris.Validate(Require);
        t.Scavenge.Validate(Require);
        t.Stash.Validate(Require);
        t.Telemetry.Validate(Require);
        t.Pursuit.Validate(Require, stages);
        t.Storyteller.Validate(Require, Cosmoteer.GameApp.Assets?.Rules is null ? null : l => RunModes.Difficulty.IsVanillaLevel(RunModes.DifficultySetting.Combat, l));
        t.Debt.Validate(Require);
        t.Settle.Validate(Require);
    }
}
