// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches.for_BranchTombstoneStorage;

public class when_recording_splice_points : Namespaces.given.a_migrated_namespace_database
{
    static readonly BranchSuffix _staging = BranchSuffix.For(new RehearsalName("Staging"));
    BranchTombstoneStorage _storage;
    EventSequenceNumber? _recorded;
    EventSequenceNumber? _unknown;
    EventSequenceNumber? _afterClearing;
    IReadOnlySet<string> _tombstones;

    async Task Establish()
    {
        _storage = new(_eventStore, _namespace, _database);
        await _storage.SetSplicePoint(_staging, "orders", "a", 7UL);
        await _storage.SetSplicePoint(_staging, "orders", "a", 12UL);
    }

    async Task Because()
    {
        _recorded = await _storage.GetSplicePoint(_staging, "orders", "a");
        _unknown = await _storage.GetSplicePoint(_staging, "orders", "b");
        _tombstones = await _storage.GetAll(_staging, "orders");
        await _storage.Clear(_staging, "orders");
        _afterClearing = await _storage.GetSplicePoint(_staging, "orders", "a");
    }

    [Fact] void should_hold_the_last_recorded_splice_point() => _recorded.ShouldEqual(new EventSequenceNumber(12UL));
    [Fact] void should_have_none_for_an_instance_it_was_not_recorded_for() => _unknown.ShouldBeNull();
    [Fact] void should_not_count_a_splice_point_as_a_tombstone() => _tombstones.ShouldBeEmpty();
    [Fact] void should_forget_it_when_the_container_is_cleared() => _afterClearing.ShouldBeNull();
}
