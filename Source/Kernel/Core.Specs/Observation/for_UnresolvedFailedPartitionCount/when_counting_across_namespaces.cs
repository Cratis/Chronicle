// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.InMemory.Observation;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Observation.for_UnresolvedFailedPartitionCount;

public class when_counting_across_namespaces : Specification
{
    IStorage _storage;
    FailedPartitionStorage _firstNamespace;
    FailedPartitionStorage _secondNamespace;
    IEnumerable<UnresolvedFailedPartitionCount> _counts;

    async Task Establish()
    {
        _storage = Substitute.For<IStorage>();
        _firstNamespace = new();
        _secondNamespace = new();
        var eventStore = _storage.GetEventStore("store");
        eventStore.Namespaces.GetAll().Returns(
        [
            new NamespaceState("first", DateTimeOffset.UnixEpoch),
            new NamespaceState("second", DateTimeOffset.UnixEpoch)
        ]);
        eventStore.GetNamespace("first").FailedPartitions.Returns(_firstNamespace);
        eventStore.GetNamespace("second").FailedPartitions.Returns(_secondNamespace);
        await _firstNamespace.Save("observer-a", new FailedPartitions
        {
            Partitions =
            [
                new() { ObserverId = "observer-a", Partition = "shared" },
                new() { ObserverId = "observer-a", Partition = "resolved", IsResolved = true }
            ]
        });
        await _firstNamespace.Save("observer-b", new FailedPartitions
        {
            Partitions = [new() { ObserverId = "observer-b", Partition = "shared" }]
        });
    }

    async Task Because() => _counts = await UnresolvedFailedPartitionCount.CountUnresolvedFailedPartitions("store", _storage);

    [Fact] void should_count_only_unresolved_partitions_across_observers_in_each_namespace() =>
        _counts.OrderBy(row => row.Namespace).ShouldEqual([new("first", 2), new("second", 0)]);

    void Destroy()
    {
        _firstNamespace.Dispose();
        _secondNamespace.Dispose();
    }
}
