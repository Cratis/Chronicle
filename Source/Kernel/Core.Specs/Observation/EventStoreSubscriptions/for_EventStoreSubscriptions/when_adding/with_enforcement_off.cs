// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_enforcement_off : given.a_service_with_an_enforced_caller
{
    protected override Authentication AuthenticationOptions => new();

    async Task Because() => await _service.Add(_request);

    [Fact] void should_add_the_definition_without_a_creator() =>
        _subscriptionsManager.Received(1).Add(
            Arg.Is<EventStoreSubscriptionDefinition>(definition => definition.Identifier.Value == "subscription" && definition.Creator == null));

    [Fact] void should_append_the_unsigned_registration() =>
        _eventSequence.Received(1).Append(
            Arg.Is<EventSourceId>(source => source.Value == "subscription"),
            Arg.Is<EventStoreSubscriptionAdded>(registration => registration.Creator == null),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>());

    [Fact] void should_not_reserve() =>
        _subscriptionsManager.DidNotReceive().Reserve(Arg.Any<EventStoreSubscriptionDefinition>(), Arg.Any<Guid>());

    [Fact] void should_not_release_a_reservation() =>
        _subscriptionsManager.DidNotReceive().ReleaseReservation(Arg.Any<EventStoreSubscriptionId>(), Arg.Any<Guid>());
}
