// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventStoreSubscriptions;

namespace Cratis.Chronicle.Specs.EventStoreSubscriptions.for_EventStoreSubscriptions.when_waiting_until_ready;

public class and_the_subscription_is_not_ready : given.subscriptions
{
    WaitForEventStoreSubscriptions _waitRequest;
    EventStoreSubscriptionReadiness _result;

    void Establish() => _service.WaitUntilReady(Arg.Any<WaitForEventStoreSubscriptions>(), Arg.Any<ProtoBuf.Grpc.CallContext>()).Returns(call =>
    {
        _waitRequest = call.Arg<WaitForEventStoreSubscriptions>();
        return new EventStoreSubscriptionsReadiness { NotReady = ["subscription"] };
    });

    async Task Because() => _result = await _subscriptions.WaitUntilReady("subscription", TimeSpan.FromSeconds(2));

    [Fact] void should_report_not_ready() => _result.ShouldEqual(EventStoreSubscriptionReadiness.NotReady);
    [Fact] void should_ask_for_the_subscription_in_its_event_store() => (_waitRequest.TargetEventStore, _waitRequest.SubscriptionIds.Single()).ShouldEqual(("target", "subscription"));
    [Fact] void should_pass_the_timeout() => _waitRequest.TimeoutMilliseconds.ShouldEqual(2000);
}
