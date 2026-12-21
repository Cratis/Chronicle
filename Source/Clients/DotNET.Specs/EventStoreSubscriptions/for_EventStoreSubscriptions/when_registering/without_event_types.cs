// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventStoreSubscriptions;

namespace Cratis.Chronicle.Specs.EventStoreSubscriptions.for_EventStoreSubscriptions.when_registering;

public class without_event_types : given.subscriptions
{
    Exception _exception;

    void Establish() => _types.All.Returns(ImmutableList<EventType>.Empty);

    async Task Because() => _exception = await Catch.Exception(() => _subscriptions.Subscribe("s", "source"));

    [Fact] void should_refuse_the_subscription() => _exception.ShouldBeOfExactType<EventStoreSubscriptionHasNoEventTypes>();
    [Fact] void should_not_register_it_with_the_kernel() => _service.DidNotReceive().Add(Arg.Any<AddEventStoreSubscriptions>());
}
