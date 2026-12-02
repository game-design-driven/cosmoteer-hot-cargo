using System.Globalization;

namespace HotCargo.Dev;

/// <summary>
/// Pure barrier state machine for the co-op autotest "mp_sync" command.
/// Each barrier gets a monotonic id and a snapshot of the participating human machine IDs (MessengerID values) that must
/// execute the barrier input and acknowledge it before the caller proceeds. Keyed by machine ID rather than player index
/// so shared-index co-op (mpshare, where two machines share player index 0) tracks every machine independently.
/// </summary>
public sealed class MpSyncModel
{
    readonly Dictionary<int, HashSet<ulong>> _pending = [];
    int _nextId;

    /// <summary>Starts a new barrier expecting acknowledgements from every machine in <paramref name="expectedMachines"/>.</summary>
    public int Start(IEnumerable<ulong> expectedMachines)
    {
        var pending = new HashSet<ulong>(expectedMachines);
        if (pending.Count == 0)
            throw new InvalidOperationException("mp_sync requires at least one human machine");
        int id = ++_nextId;
        _pending[id] = pending;
        return id;
    }

    /// <summary>Records that <paramref name="machineId"/> executed barrier <paramref name="barrierId"/>. Ignores unknown or pruned barriers.</summary>
    public void Ack(int barrierId, ulong machineId)
    {
        if (_pending.TryGetValue(barrierId, out var set))
            set.Remove(machineId);
    }

    /// <summary>True when every expected machine has acknowledged <paramref name="barrierId"/>.</summary>
    public bool IsComplete(int barrierId) =>
        _pending.TryGetValue(barrierId, out var set) && set.Count == 0;

    /// <summary>Remaining machine IDs that have not yet acknowledged <paramref name="barrierId"/>, in sorted order.</summary>
    public ulong[] Pending(int barrierId) =>
        _pending.TryGetValue(barrierId, out var set) ? set.Order().ToArray() : [];

    /// <summary>Drops tracking state for a finished or abandoned barrier.</summary>
    public void Prune(int barrierId) => _pending.Remove(barrierId);

    /// <summary>Parses the optional timeout argument of "mp_sync [timeoutSeconds]".</summary>
    public static double ParseTimeout(string arg, double defaultSeconds)
    {
        if (string.IsNullOrWhiteSpace(arg)) return defaultSeconds;
        if (!double.TryParse(arg.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
            || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0)
            throw new InvalidOperationException($"mp_sync timeout must be a positive number of seconds, not '{arg}'");
        return seconds;
    }
}
