// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class an_identical_subscription_with_only_a_reservation : given.a_service_with_an_enforced_caller
{
    void Establish() => _existing =
    [
        new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition(new EventStoreSubscriptionId("subscription"), new Concepts.EventStoreName("source-event-store"), [])
        {
            Creator = new EventStoreSubscriptionCreator(_caller.Issuer, _caller.Subject, _caller.IsClient),
            Reservation = Guid.NewGuid()
        }
    ];

    async Task Because() => await _service.Add(_request);

    [Fact] void should_still_commit_the_proof() =>
        _eventSequence.Received(1).AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
}
