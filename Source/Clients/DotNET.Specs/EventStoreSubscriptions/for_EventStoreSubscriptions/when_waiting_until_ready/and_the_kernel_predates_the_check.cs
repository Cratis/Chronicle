// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventStoreSubscriptions;
using Grpc.Core;

namespace Cratis.Chronicle.Specs.EventStoreSubscriptions.for_EventStoreSubscriptions.when_waiting_until_ready;

public class and_the_kernel_predates_the_check : given.subscriptions
{
    EventStoreSubscriptionReadiness _result;

    void Establish() => _service.WaitUntilReady(Arg.Any<WaitForEventStoreSubscriptions>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
        .Returns<Task<EventStoreSubscriptionsReadiness>>(_ => throw new RpcException(new Status(StatusCode.Unimplemented, "unknown method")));

    async Task Because() => _result = await _subscriptions.WaitUntilReady("subscription", TimeSpan.FromSeconds(2));

    [Fact] void should_report_unknown() => _result.ShouldEqual(EventStoreSubscriptionReadiness.Unknown);
}
