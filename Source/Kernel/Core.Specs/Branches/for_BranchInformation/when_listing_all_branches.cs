// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Branches.for_BranchInformation;

public class when_listing_all_branches : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    Storage.InMemory.Branches.BranchCatalogStorage _catalog;
    IStorage _storage;
    BranchInformation[] _fromTheNamespace;
    BranchInformation[] _fromTheRehearsal;
    BranchStatus _recorded;

    async Task Establish()
    {
        _catalog = new();
        await _catalog.Save(BranchDescriptor.ForBranch("Simulation", "run-1", BranchOrigin.Main, 41UL, [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(10)), _now.AddHours(-3)));
        await _catalog.Save(BranchDescriptor.ForRehearsal("Staging", true, _now.AddDays(-1)) with { Status = BranchStatus.Merged });

        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        @namespace.Branches.Returns(_catalog);
        var eventStore = Substitute.For<IEventStoreStorage>();
        eventStore.GetNamespace("tenant-a").Returns(@namespace);
        _storage = Substitute.For<IStorage>();
        _storage.GetEventStore("shop").Returns(eventStore);
    }

    async Task Because()
    {
        _fromTheNamespace = [.. await BranchInformation.AllBranches("shop", "tenant-a", _storage)];
        _fromTheRehearsal = [.. await BranchInformation.AllBranches("shop", BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace, _storage)];
        _recorded = (await _catalog.Get("Simulation", "run-1"))!.Status;
    }

    [Fact] void should_list_ended_rehearsals_and_branches_in_the_order_they_started() => _fromTheNamespace.Select(_ => _.Name).ShouldEqualInOrder(["Staging", "Simulation"]);
    [Fact] void should_keep_a_merged_rehearsal_merged() => _fromTheNamespace[0].Status.ShouldEqual(BranchStatus.Merged);
    [Fact] void should_show_a_branch_whose_lease_ran_out_as_expired() => _fromTheNamespace[1].Status.ShouldEqual(BranchStatus.Expired);
    [Fact] void should_address_each_in_a_namespace_of_its_own() => _fromTheNamespace[1].Namespace.ShouldEqual(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1").ScopedNamespace.Value);
    [Fact] void should_list_the_catalog_of_the_namespace_from_a_rehearsal() => _fromTheRehearsal.Select(_ => _.Name).ShouldEqualInOrder(["Staging", "Simulation"]);
    [Fact] void should_leave_recording_the_status_to_the_catalog() => _recorded.ShouldEqual(BranchStatus.Active);
}
