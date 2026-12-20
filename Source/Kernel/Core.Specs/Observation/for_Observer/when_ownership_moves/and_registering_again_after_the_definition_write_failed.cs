// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_registering_again_after_the_definition_write_failed : given.a_live_observer_with_guarded_state
{
    readonly Storage.InMemory.Observation.ObserverStateStorage _other = new();
    bool _failNextDefinitionWrite = true;
    ObserverState _otherAfterFailure;

    protected override ObserverKey _observerKey => new(_observerId, "orders", EventStoreNamespaceName.NotSet, EventSequenceId.Log);

    async Task Establish()
    {
        EventSequenceId inbox = "inbox-orders";
        _storedDefinition = _storedDefinition with { EventSequenceId = inbox };
        _definitionStorage.State = _storedDefinition;
        await _guarded.ClaimOwnership(_observerId, inbox);
        (await _other.Save(new() { Identifier = _observerId, LastHandledEventSequenceNumber = 42, NextEventSequenceNumber = 43 }, inbox, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        var otherNamespace = Substitute.For<Storage.IEventStoreNamespaceStorage>();
        otherNamespace.Observers.Returns(_other);
        _eventStoreStorage.GetNamespace("other").Returns(otherNamespace);
        _eventStoreStorage.Namespaces.GetAll().Returns([
            new NamespaceState(_observerKey.Namespace, DateTimeOffset.UnixEpoch),
            new NamespaceState("other", DateTimeOffset.UnixEpoch)
        ]);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)100UL);
        _eventStoreStorage.Observers.Save(Arg.Any<ObserverDefinition>()).Returns(call =>
        {
            if (_failNextDefinitionWrite)
            {
                _failNextDefinitionWrite = false;
                throw new InvalidOperationException("The definition write failed.");
            }

            _storedDefinition = call.Arg<ObserverDefinition>() with { };
            return Task.CompletedTask;
        });
    }

    async Task Because()
    {
        await Catch.Exception(() => _observer.SubscribeToAllEvents<NullObserverSubscriber>(ObserverType.Reactor, SiloAddress.Zero));
        _otherAfterFailure = await _other.Get(_observerId);
        await _observer.SubscribeToAllEvents<NullObserverSubscriber>(ObserverType.Reactor, SiloAddress.Zero);
    }

    void Destroy() => _other.Dispose();

    [Fact] void should_have_persisted_the_tail_before_the_failure() => _otherAfterFailure.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)101UL);
    [Fact] void should_not_have_claimed_before_the_failure() => _otherAfterFailure.Owner.ShouldEqual((EventSequenceId)"inbox-orders");
    [Fact] async Task should_end_at_the_tail() => (await _other.Get(_observerId)).NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)101UL);
    [Fact] async Task should_claim_the_other_namespace() => (await _other.Get(_observerId)).Owner.ShouldEqual(EventSequenceId.Log);
    [Fact] async Task should_claim_the_current_namespace() => (await _guarded.Get(_observerId)).Owner.ShouldEqual(EventSequenceId.Log);
}
