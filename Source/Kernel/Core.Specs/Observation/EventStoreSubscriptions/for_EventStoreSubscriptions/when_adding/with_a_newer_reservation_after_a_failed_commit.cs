// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_a_newer_reservation_after_a_failed_commit : given.a_service_with_an_enforced_caller
{
    void Establish()
    {
        var reserved = new List<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>();
        _subscriptionsManager.GetSubscriptionDefinitions().Returns(_ => reserved.ToArray());
        _subscriptionsManager.Add(Arg.Do<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>(definition =>
        {
            reserved.RemoveAll(_ => _.Identifier == definition.Identifier);
            reserved.Add(definition);
        }));

        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(_ =>
            {
                // Someone else reserved the subscription while this call was failing to commit.
                reserved[0] = reserved[0] with { Reservation = Guid.NewGuid() };
                return new AppendManyResult { ConcurrencyCheckPerformed = true, ConcurrencyViolations = [new ConcurrencyViolation("subscription", 3, 4)] };
            });
    }

    async Task Because() => await Catch.Exception(() => _service.Add(_request));

    [Fact] void should_leave_the_newer_reservation_alone() =>
        _subscriptionsManager.DidNotReceive().Remove(Arg.Any<EventStoreSubscriptionId>());
}
