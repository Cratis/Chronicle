// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_starting;

public class a_branch_from_main : given.a_branch_catalog
{
    BranchDescriptor _branch;
    BranchDescriptor? _saved;

    async Task Because()
    {
        _branch = await StartSimulation();
        _saved = await _storage.Get("Simulation", "run-1");
    }

    [Fact] void should_fork_at_the_tail_of_the_event_log() => _branch.ForkPoint.ShouldEqual(_tail);
    [Fact] void should_be_active() => _branch.Status.ShouldEqual(BranchStatus.Active);
    [Fact] void should_save_it_in_the_catalog() => _saved.ShouldEqual(_branch);
    [Fact] void should_record_that_it_started() => _appended.ShouldContainOnly(new BranchStarted("Simulation", "run-1", BranchOrigin.Main, _tail, _branch.Tags, TimeSpan.FromHours(10), TimeSpan.FromHours(5), _started.AddHours(10)));
    [Fact] void should_prepare_its_storage_in_the_namespace() => _branchNamespaceStorage.Received(1).PrepareBranchStorage();
    [Fact] void should_prepare_the_storage_of_the_branch() => _eventStoreStorage.Received().GetNamespace(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1").ScopedNamespace);
    [Fact] void should_sweep_the_catalog_while_it_has_a_lease() => _silo.ReminderRegistry.Mock.Verify(registry => registry.RegisterOrUpdateReminder(Moq.It.IsAny<Orleans.Runtime.GrainId>(), BranchCatalog.SweepReminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1)), Moq.Times.Once);
}
