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

    /// <summary>Area validators registered in Mod.Boot (*Area.Register). Each checks its own tunables section using the passed require callback.</summary>
    public static readonly List<Action<Tunables, Action<bool, string>>> Validators = [];

    /// <summary>Rejects values that would break sim logic later, so that the last valid values stay in effect (spec 53).</summary>
    public static void Validate(Tunables t)
    {
        static void Require(bool ok, string what) { if (!ok) throw new InvalidDataException(what); }
        Require(t.Heat.HeatMultiplierByUnits.Length > 0, "Heat.HeatMultiplierByUnits must not be empty");
        for (int i = 1; i < t.Heat.Stages.Length; i++)
            Require(t.Heat.Stages[i].Heat >= t.Heat.Stages[i - 1].Heat, "Heat.Stages must be ordered by Heat");
        Require(t.Heat.HeatCarryOverFraction is >= 0 and <= 1, "Heat.HeatCarryOverFraction must be 0 to 1");
        foreach (var validate in Validators) validate(t, Require);
    }
}
