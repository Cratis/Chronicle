// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_withdrawing;

public class with_a_covered_registration_between_read_and_append : given.a_manager_over_several_namespaces
{
    IEventSequence _sequence;
    bool _withdrawn;

    void Establish()
    {
        _sequence = Substitute.For<IEventSequence>();
        _silo.AddProbe<IEventSequence>(_ => _sequence);
    }

    async Task Because()
    {
        var id = new EventStoreSubscriptionId(SubscriptionName);
        var touch = await _manager.GetTouch(id);
        await _manager.TryTouch(id, EventSequenceNumber.First);
        EventToAppend[] events = [new(EventSourceType.Default, id.Value, EventStreamType.All, EventStreamId.Default, typeof(EventStoreSubscriptionRemoved).GetEventType(), [], new())];
        _withdrawn = await _manager.TryAppendWithdrawal(id, (EventSequenceNumber.First, touch.ActivationId, touch.Counter), events, Identity.System);
    }

    [Fact] void should_refuse_the_withdrawal() => _withdrawn.ShouldBeFalse();
    [Fact] void should_not_append() => _sequence.ReceivedCalls().ShouldBeEmpty();
}
