// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Grpc.Core;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Projections.for_ProjectionCaughtUp.when_waiting;

public class and_the_kernel_does_not_support_the_wait : given.two_projections
{
    Exception _error;

    void Establish() => _observers.WaitForCaughtUp(Arg.Any<WaitForObserversCaughtUpRequest>(), Arg.Any<CallContext>())
        .Returns(Task.FromException<WaitForObserverCompletionResponse>(new RpcException(new Status(StatusCode.Unimplemented, "unimplemented"))));

    async Task Because() => _error = await Catch.Exception(() => _projections.GetHandlerFor<InboxProjection>().WaitTillCaughtUp());

    [Fact] void should_report_the_missing_kernel_capability() => _error.ShouldBeOfExactType<KernelDoesNotSupportCaughtUpWait>();
}
