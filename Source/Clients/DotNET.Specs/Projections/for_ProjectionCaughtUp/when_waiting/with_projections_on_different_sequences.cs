// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.EventSequences;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Projections.for_ProjectionCaughtUp.when_waiting;

public class with_projections_on_different_sequences : given.two_projections
{
    ProjectionCaughtUpResult _result;

    void Establish()
    {
        _observers.WaitForCaughtUp(
            Arg.Is<WaitForObserversCaughtUpRequest>(request =>
                request.EventSequenceId == "chosen-sequence" && request.ObserverIds.SequenceEqual(new[] { "inbox-projection" }) && request.TimeoutMilliseconds == 0),
            Arg.Any<CallContext>())
            .Returns(new WaitForObserverCompletionResponse { TimedOut = true, OutstandingObservers = ["inbox-projection"] });
        _observers.WaitForCaughtUp(
            Arg.Is<WaitForObserversCaughtUpRequest>(request =>
                request.EventSequenceId == EventSequenceId.Log.Value && request.ObserverIds.SequenceEqual(new[] { "log-projection" }) && request.TimeoutMilliseconds == 0),
            Arg.Any<CallContext>())
            .Returns(new WaitForObserverCompletionResponse
            {
                FailedPartitions = [new FailedPartition { ObserverId = "log-projection", Partition = "partition-a" }]
            });
    }

    async Task Because() => _result = await _projections.WaitTillCaughtUp([typeof(InboxProjection), typeof(LogModel)], Timeout.InfiniteTimeSpan);

    [Fact]
    void should_report_outstanding_and_failed_projections_from_both_sequences()
    {
        _result.IsCaughtUp.ShouldBeFalse();
        _result.TimedOut.ShouldBeTrue();
        _result.OutstandingProjections.ShouldContainOnly("inbox-projection");
        var failedPartition = _result.FailedPartitions.Single();
        failedPartition.ObserverId.Value.ShouldEqual("log-projection");
        failedPartition.Partition.Value.ShouldEqual("partition-a");
    }
}
