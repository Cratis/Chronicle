// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventStoreSubscriptions;

namespace Cratis.Chronicle.Specs.EventStoreSubscriptions.for_EventStoreSubscriptions.when_waiting_until_ready;

public class and_the_subscription_is_ready : given.subscriptions
{
    EventStoreSubscriptionReadiness _result;

    void Establish() => _service.WaitUntilReady(Arg.Any<WaitForEventStoreSubscriptions>(), Arg.Any<ProtoBuf.Grpc.CallContext>()).Returns(new EventStoreSubscriptionsReadiness());

    async Task Because() => _result = await _subscriptions.WaitUntilReady("subscription", TimeSpan.FromSeconds(2));

    [Fact] void should_report_ready() => _result.ShouldEqual(EventStoreSubscriptionReadiness.Ready);
}
