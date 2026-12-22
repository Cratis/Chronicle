// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Namespaces;
using InMemorySequence = Cratis.Chronicle.Storage.InMemory.EventSequences.EventSequenceStorage;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceSnapshot.when_observing;

public class with_a_rehearsal_in_the_store : given.a_durable_snapshot
{
    OccurrenceSnapshot _snapshot;

    void Establish()
    {
        var rehearsal = BranchScope.ForRehearsal(_namespace, "Staging").ScopedNamespace;
        var own = new InMemorySequence(_storeName, rehearsal, EventSequenceId.Log, Substitute.For<IIdentityStorage>());
        var rehearsalStorage = Substitute.For<IEventStoreNamespaceStorage>();
        var sequence = BranchEventSequences.For(rehearsal, EventSequenceId.Log, own, () => _store);
        rehearsalStorage.GetEventSequence(EventSequenceId.Log).Returns(sequence);
        _store.GetNamespace(rehearsal).Returns(rehearsalStorage);
        _store.Namespaces.GetAll().Returns(Task.FromResult<IEnumerable<NamespaceState>>([
            new(_namespace, DateTimeOffset.UnixEpoch), new(rehearsal, DateTimeOffset.UnixEpoch)]));
    }

    async Task Because()
    {
        var snapshots = await OccurrenceSnapshot.ObserveOccurrences(_storeName, _namespace.Value, _occurrence.Trigger.Value, _storage, applicationScope: true)
            .Timeout(TimeSpan.FromSeconds(10)).FirstAsync().ToTask();
        _snapshot = snapshots.Single();
    }

    [Fact] void should_emit_the_production_occurrence() => _snapshot.Id.ShouldEqual(_occurrence.Id.Value);
    [Fact] void should_include_the_production_receipt() => _snapshot.Receipts.Single().Namespace.ShouldEqual(_namespace.Value);
}
