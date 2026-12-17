// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

/// <summary>
/// Base for specs of an observer on the event log of the 'orders' store whose stored definition sits on an inbox, with a second namespace holding progress.
/// </summary>
public abstract class a_move_from_an_inbox : given.a_live_observer_with_guarded_state
{
    protected readonly Storage.InMemory.Observation.ObserverStateStorage _other = new();
    protected readonly Storage.InMemory.Observation.ObserverStateStorage _empty = new();

    protected override ObserverKey _observerKey => new(_observerId, "orders", EventStoreNamespaceName.NotSet, EventSequenceId.Log);

    protected virtual EventSequenceId PreviousSequence => "inbox-orders";

    protected virtual EventSequenceNumber LogTail => 100UL;

    protected virtual ObserverType ObserverTypeToSubscribe => ObserverType.Reactor;

    async Task Establish()
    {
        _storedDefinition = _storedDefinition with { EventSequenceId = PreviousSequence };
        _definitionStorage.State = _storedDefinition;
        await _guarded.ClaimOwnership(_observerId, PreviousSequence);
        (await _other.Save(new() { Identifier = _observerId, LastHandledEventSequenceNumber = 42, NextEventSequenceNumber = 43 }, PreviousSequence, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        var otherNamespace = Substitute.For<Storage.IEventStoreNamespaceStorage>();
        otherNamespace.Observers.Returns(_other);
        var emptyNamespace = Substitute.For<Storage.IEventStoreNamespaceStorage>();
        emptyNamespace.Observers.Returns(_empty);
        _eventStoreStorage.GetNamespace("other").Returns(otherNamespace);
        _eventStoreStorage.GetNamespace("empty").Returns(emptyNamespace);
        _eventStoreStorage.Namespaces.GetAll().Returns([
            new NamespaceState(_observerKey.Namespace, DateTimeOffset.UnixEpoch),
            new NamespaceState("other", DateTimeOffset.UnixEpoch),
            new NamespaceState("empty", DateTimeOffset.UnixEpoch)
        ]);
        _eventSequence.GetTailSequenceNumber().Returns(LogTail);
    }

    async Task Because() => await _observer.SubscribeToAllEvents<NullObserverSubscriber>(ObserverTypeToSubscribe, SiloAddress.Zero);

    void Destroy()
    {
        _other.Dispose();
        _empty.Dispose();
    }
}
