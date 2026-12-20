// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_withdrawing;

public class with_a_reserved_event_store : given.an_event_store_subscriptions_service
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _service.Withdraw(new() { TargetEventStore = "System", Identifier = "subscription" }));

    [Fact] void should_refuse_the_request() => ((RpcException)_error).StatusCode.ShouldEqual(StatusCode.InvalidArgument);
    [Fact] void should_not_read_history() => _storage.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_call_any_grain() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
