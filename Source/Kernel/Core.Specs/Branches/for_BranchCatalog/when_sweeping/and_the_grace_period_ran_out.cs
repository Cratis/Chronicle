// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_sweeping;

public class and_the_grace_period_ran_out : given.a_branch_catalog
{
    BranchDescriptor? _branch;

    async Task Establish()
    {
        await StartSimulation();
        _appended.Clear();
        _clock.Now = _started.AddHours(16);
    }

    async Task Because()
    {
        await _catalog.ReceiveReminder(BranchCatalog.SweepReminderName, default);
        _branch = await _storage.Get("Simulation", "run-1");
    }

    [Fact] void should_mark_storage_removal_pending() => _branch!.StorageRemovalPending.ShouldBeTrue();
    [Fact] void should_purge_the_branch() => _branch!.Status.ShouldEqual(BranchStatus.Purged);
    [Fact] void should_start_deleting_what_it_stored() => _storageCleanup.Received(1).StartRemoving(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1"));

    [Fact]
    void should_record_every_transition_in_order() => _appended.ShouldEqualInOrder(
    [
        new BranchExpiring("Simulation", "run-1", _started.AddHours(10)),
        new BranchExpired("Simulation", "run-1", _started.AddHours(15)),
        new BranchPurged("Simulation", "run-1")
    ]);
}
