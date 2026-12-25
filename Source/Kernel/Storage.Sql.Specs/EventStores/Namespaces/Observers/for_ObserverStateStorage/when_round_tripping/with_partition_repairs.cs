// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_round_tripping;

public class with_partition_repairs : given.an_observer_state_storage
{
    static readonly PartitionRepairState _selected = new("a", PartitionRepairReason.Requested, PartitionRepairScope.Partition, new(42UL, true, [new("chosen", 2U)]), new(7));
    static readonly PartitionRepairState _everything = new("b", PartitionRepairReason.ContentChanged, PartitionRepairScope.WholeObserver, null, new(8));

    KernelObserverState _legacy;
    KernelObserverState _saved;
    KernelObserverState _renamed;
    KernelObserverState _cleared;
    string? _clearedColumn;

    async Task Because()
    {
        await Save(new() { Identifier = "legacy" }, ObserverStateRevision.Absent);
        _legacy = await _storage.Get("legacy");

        await Save(new() { Identifier = "observer", PartitionRepairs = [_selected, _everything] }, ObserverStateRevision.Absent);
        _saved = await _storage.Get("observer");

        await _storage.Rename("observer", "renamed");
        _renamed = await _storage.Get("renamed");

        await Save(_renamed with { PartitionRepairs = [] }, (await _storage.GetVersioned("renamed")).Revision);
        _cleared = await _storage.Get("renamed");
        await using var context = CreateContext();
        _clearedColumn = context.Observers.Where(observer => observer.Id == (Concepts.Observation.ObserverId)"renamed").Select(observer => observer.PartitionRepairs).Single();
    }

    [Fact] void should_read_a_record_without_requests_as_none() => _legacy.PartitionRepairs.ShouldBeNull();
    [Fact] void should_keep_the_requests_in_order() => _saved.PartitionRepairs.Select(_ => (string)_.Partition.Value).ShouldEqual(["a", "b"]);
    [Fact] void should_keep_the_reasons() => _saved.PartitionRepairs.Select(_ => _.Reason).ShouldEqual([PartitionRepairReason.Requested, PartitionRepairReason.ContentChanged]);
    [Fact] void should_keep_the_scopes() => _saved.PartitionRepairs.Select(_ => _.Scope).ShouldEqual([PartitionRepairScope.Partition, PartitionRepairScope.WholeObserver]);
    [Fact] void should_keep_the_requested_position() => _saved.PartitionRepairs[0].Coverage.Through.ShouldEqual(_selected.Coverage.Through);
    [Fact] void should_keep_whether_other_counts_are_retained() => _saved.PartitionRepairs[0].Coverage.RetainOtherCounts.ShouldBeTrue();
    [Fact] void should_keep_the_requested_event_types() => _saved.PartitionRepairs[0].Coverage.EventTypes.ShouldEqual(_selected.Coverage.EventTypes);
    [Fact] void should_keep_a_request_for_everything() => _saved.PartitionRepairs[1].Coverage.ShouldBeNull();
    [Fact] void should_keep_when_they_were_requested() => _saved.PartitionRepairs.Select(_ => _.RequestedAt.Value).ShouldEqual([7UL, 8UL]);
    [Fact] void should_keep_the_requests_when_renaming() => _renamed.PartitionRepairs.Length.ShouldEqual(2);
    [Fact] void should_clear_the_requests() => _cleared.PartitionRepairs.ShouldBeNull();
    [Fact] void should_remove_the_stored_value() => _clearedColumn.ShouldBeNull();

    async Task Save(KernelObserverState state, ObserverStateRevision revision) =>
        (await _storage.Save(state, EventSequenceId.Log, revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
}
