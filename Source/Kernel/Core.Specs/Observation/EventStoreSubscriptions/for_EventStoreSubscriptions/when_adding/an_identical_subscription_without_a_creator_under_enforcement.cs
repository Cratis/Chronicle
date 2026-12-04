// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class an_identical_subscription_without_a_creator_under_enforcement : given.a_service_with_an_enforced_caller
{
    void Establish() => _existing =
    [
        new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition(new EventStoreSubscriptionId("subscription"), new Concepts.EventStoreName("source-event-store"), [])
    ];

    async Task Because()
    {
        await _service.Add(_request);

        // The reservation now carries the caller, so a second identical add changes nothing.
        _existing = [_subscriptionsManager.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(IEventStoreSubscriptionsManager.Add)).Select(call => call.GetArguments()[0]).OfType<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>().Single()];
        await _service.Add(_request);
    }

    [Fact] void should_bind_the_caller_as_creator_in_the_reservation() =>
        _subscriptionsManager.Received(1).Add(Arg.Is<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>(definition => definition.Creator != null && definition.Creator.Subject == _caller.Subject));

    [Fact] void should_append_one_proven_registration_only() =>
        _eventSequence.Received(1).AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
}
