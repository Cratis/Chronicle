// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class when_the_signed_append_throws : given.a_service_with_an_enforced_caller
{
    readonly InvalidOperationException _failure = new("Append failed");
    Exception _error;

    void Establish() =>
        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .ThrowsAsync(_failure);

    async Task Because() => _error = await Catch.Exception(() => _service.Add(_request));

    [Fact] void should_release_the_reservation_with_its_token() =>
        _subscriptionsManager.Received(1).ReleaseReservation(new EventStoreSubscriptionId("subscription"), ReservationToken());

    [Fact] void should_surface_the_append_failure() => _error.ShouldBeSame(_failure);
}
