using HotCargo.Dev;
using Xunit;

namespace HotCargo.Tests;

public class MpSyncModelTests
{
    [Fact]
    public void Single_machine_barrier_completes_on_its_own_ack()
    {
        var sync = new MpSyncModel();
        int id = sync.Start([0x1001UL]);

        Assert.False(sync.IsComplete(id));
        Assert.Equal([0x1001UL], sync.Pending(id));

        sync.Ack(id, 0x1001UL);
        Assert.True(sync.IsComplete(id));
        Assert.Empty(sync.Pending(id));
    }

    [Fact]
    public void Two_and_three_machine_barriers_wait_for_every_machine()
    {
        var sync = new MpSyncModel();
        int id = sync.Start([0x30UL, 0x10UL, 0x20UL]);

        Assert.Equal([0x10UL, 0x20UL, 0x30UL], sync.Pending(id));

        sync.Ack(id, 0x10UL);
        Assert.False(sync.IsComplete(id));
        Assert.Equal([0x20UL, 0x30UL], sync.Pending(id));

        // Duplicate and unknown machine acks do not prematurely complete the barrier.
        sync.Ack(id, 0x10UL);
        sync.Ack(id, 0x99UL);
        Assert.False(sync.IsComplete(id));

        sync.Ack(id, 0x30UL);
        Assert.False(sync.IsComplete(id));
        Assert.Equal([0x20UL], sync.Pending(id));

        sync.Ack(id, 0x20UL);
        Assert.True(sync.IsComplete(id));
        Assert.Empty(sync.Pending(id));
    }

    [Fact]
    public void Shared_index_machines_with_distinct_ids_are_tracked_independently()
    {
        var sync = new MpSyncModel();
        // Both host and shared client hold player index 0, but each has a distinct MessengerID.
        int id = sync.Start([0xA1UL, 0xB2UL]);

        sync.Ack(id, 0xA1UL);
        Assert.False(sync.IsComplete(id));
        Assert.Equal([0xB2UL], sync.Pending(id));

        sync.Ack(id, 0xB2UL);
        Assert.True(sync.IsComplete(id));
    }

    [Fact]
    public void Sequential_barriers_get_distinct_ids_and_stale_acks_do_not_bleed()
    {
        var sync = new MpSyncModel();
        int first = sync.Start([1UL, 2UL]);
        int second = sync.Start([1UL, 2UL]);

        Assert.True(second > first);

        sync.Ack(first, 1UL);
        sync.Ack(first, 2UL);
        Assert.True(sync.IsComplete(first));
        Assert.False(sync.IsComplete(second));

        sync.Prune(first);
        Assert.False(sync.IsComplete(first));
        Assert.Empty(sync.Pending(first));

        // Late ack for pruned barrier is ignored and does not affect the active barrier.
        sync.Ack(first, 1UL);
        Assert.Equal([1UL, 2UL], sync.Pending(second));
    }

    [Fact]
    public void Start_requires_at_least_one_machine()
    {
        var sync = new MpSyncModel();
        Assert.Throws<InvalidOperationException>(() => sync.Start([]));
    }

    [Fact]
    public void ParseTimeout_accepts_empty_and_positive_and_rejects_bad_values()
    {
        Assert.Equal(120, MpSyncModel.ParseTimeout("", 120));
        Assert.Equal(120, MpSyncModel.ParseTimeout("   ", 120));
        Assert.Equal(45.5, MpSyncModel.ParseTimeout("45.5", 120));
        Assert.Throws<InvalidOperationException>(() => MpSyncModel.ParseTimeout("0", 120));
        Assert.Throws<InvalidOperationException>(() => MpSyncModel.ParseTimeout("-5", 120));
        Assert.Throws<InvalidOperationException>(() => MpSyncModel.ParseTimeout("abc", 120));
        Assert.Throws<InvalidOperationException>(() => MpSyncModel.ParseTimeout("NaN", 120));
    }
}
