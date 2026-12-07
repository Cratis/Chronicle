// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class when_reserve_throws : given.a_service_with_an_enforced_caller
{
    readonly InvalidOperationException _failure = new("Reserve failed");
    Exception _error;

    void Establish() => _subscriptionsManager.Reserve(Arg.Any<EventStoreSubscriptionDefinition>(), Arg.Any<Guid>()).ThrowsAsync(_failure);

    async Task Because() => _error = await Catch.Exception(() => _service.Add(_request));

    [Fact] void should_release_the_reservation_with_its_token() =>
        _subscriptionsManager.Received(1).ReleaseReservation(new EventStoreSubscriptionId("subscription"), ReservationToken());

    [Fact] void should_surface_the_reserve_failure() => _error.ShouldBeSame(_failure);
}
