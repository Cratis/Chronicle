// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_the_signed_append_never_committing : given.a_service_with_an_enforced_caller
{
    Exception _error;

    void Establish()
    {
        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(new AppendManyResult { ConcurrencyCheckPerformed = true, ConcurrencyViolations = [new ConcurrencyViolation("subscription", 3, 4)] });
    }

    async Task Because() => _error = await Catch.Exception(() => _service.Add(_request));

    [Fact] void should_fail_the_add() => _error.ShouldBeOfExactType<InvalidOperationException>();

    [Fact] void should_roll_the_reservation_back() =>
        _subscriptionsManager.Received(1).ReleaseReservation(new EventStoreSubscriptionId("subscription"), ReservationToken());

    [Fact] void should_attempt_the_signed_append_up_to_the_retry_limit() =>
        _eventSequence.Received(8).AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
}
