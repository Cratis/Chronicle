// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_a_new_reactor_reads_its_own_store_log : given.a_live_observer_with_guarded_state
{
    readonly Storage.InMemory.Observation.ObserverStateStorage _other = new();

    protected override ObserverKey _observerKey => new(_observerId, "orders", EventStoreNamespaceName.NotSet, EventSequenceId.Log);

    async Task Establish()
    {
        await _guarded.Delete(_observerId);
        _storedDefinition = _storedDefinition with { EventSequenceId = EventSequenceId.Unspecified };
        _definitionStorage.State = _storedDefinition;
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)100UL);
        var otherNamespace = Substitute.For<Storage.IEventStoreNamespaceStorage>();
        otherNamespace.Observers.Returns(_other);
        _eventStoreStorage.GetNamespace("other").Returns(otherNamespace);
        _eventStoreStorage.Namespaces.GetAll().Returns([
            new NamespaceState(_observerKey.Namespace, DateTimeOffset.UnixEpoch),
            new NamespaceState("other", DateTimeOffset.UnixEpoch)
        ]);
    }

    void Destroy() => _other.Dispose();

    async Task Because() => await _observer.SubscribeToAllEvents<NullObserverSubscriber>(ObserverType.Reactor, SiloAddress.Zero);

    [Fact] async Task should_leave_another_namespace_without_state() => (await _other.GetAll()).ShouldBeEmpty();
}
