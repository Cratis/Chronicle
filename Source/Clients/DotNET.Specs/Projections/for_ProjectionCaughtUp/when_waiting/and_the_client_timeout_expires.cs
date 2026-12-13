// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Projections.for_ProjectionCaughtUp.when_waiting;

public class and_the_client_timeout_expires : given.two_projections
{
    ProjectionCaughtUpResult _result;

    void Establish() => _observers.WaitForCaughtUp(Arg.Any<WaitForObserversCaughtUpRequest>(), Arg.Any<CallContext>())
        .Returns(call => WithholdResponseUntilCancelled(call.ArgAt<CallContext>(1).CancellationToken));

    async Task Because() => _result = await _projections.GetHandlerFor<InboxProjection>().WaitTillCaughtUp(TimeSpan.FromMilliseconds(1));

    [Fact]
    void should_report_a_timeout_without_claiming_success_or_failure_details()
    {
        _result.IsCaughtUp.ShouldBeFalse();
        _result.TimedOut.ShouldBeTrue();
        _result.FailedPartitions.ShouldBeEmpty();
        _result.OutstandingProjections.ShouldBeEmpty();
    }

    static Task<WaitForObserverCompletionResponse> WithholdResponseUntilCancelled(CancellationToken cancellationToken)
    {
        var response = new TaskCompletionSource<WaitForObserverCompletionResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        cancellationToken.Register(() => response.TrySetCanceled(cancellationToken));
        return response.Task;
    }
}
