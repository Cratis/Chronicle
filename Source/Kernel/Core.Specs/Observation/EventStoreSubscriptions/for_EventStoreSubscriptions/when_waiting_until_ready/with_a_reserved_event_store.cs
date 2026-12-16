// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Grpc.Core;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_waiting_until_ready;

public class with_a_reserved_event_store : given.an_event_store_subscriptions_service
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _service.WaitUntilReady(new WaitForEventStoreSubscriptions { TargetEventStore = "System", SubscriptionIds = ["some-subscription"], TimeoutMilliseconds = 1000 }));

    [Fact] void should_refuse_the_request() => _error.ShouldBeOfExactType<RpcException>();
    [Fact] void should_not_call_any_grain() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
