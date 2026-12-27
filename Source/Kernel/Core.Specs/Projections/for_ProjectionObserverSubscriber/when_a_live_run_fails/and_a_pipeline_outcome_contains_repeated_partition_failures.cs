// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

[PerFactSpecificationLifecycle]
public class and_a_pipeline_outcome_contains_repeated_partition_failures : given.a_run_using_the_projection_pipeline
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task should_report_one_attempt_at_the_earliest_event(bool interrupted, bool fencedRetry)
    {
        var partition = (Key)"another-partition";
        var indexedPartition = partition with { ArrayIndexers = new([new(PropertyPath.Root.AddArrayIndex("children"), new("id"), "child")]) };
        var later = new FailedPartition(indexedPartition, 8UL) { Reason = "later write", OutcomeUnknown = true };
        var earliest = new FailedPartition(partition, 7UL) { Reason = "earlier write" };
        var attempt = 0;
        _projection.SupportsFencedGlobalWrites.Returns(fencedRetry);
        var step = Substitute.For<ICanPerformProjectionPipelineStep>();
        step.Perform(_projection, Arg.Any<ProjectionEventContext>()).Returns(call =>
        {
            var context = call.Arg<ProjectionEventContext>();
            if (++attempt == 1)
            {
                context.AddFailedPartition(later);
                if (fencedRetry)
                {
                    throw new SinkWriteConflictException(partition);
                }
            }

            context.AddFailedPartition(earliest);
            context.AddFailedPartition(earliest);
            if (interrupted)
            {
                throw new InvalidOperationException("handling failed");
            }

            return ValueTask.FromResult(context);
        });
        UsePipeline(step);

        await Deliver(ObservationOrigin.Live, _event);

        _result.State.ShouldEqual(interrupted ? ObserverSubscriberState.Failed : ObserverSubscriberState.Ok);
        await _observer.Received(1).PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);
        await _observer.Received(1).PartitionFailed(partition, earliest.EventSequenceNumber,
            Arg.Is<IEnumerable<string>>(messages => messages.SequenceEqual(new[] { ProjectionBulkFailures.MessageFor(earliest) })), string.Empty, FailureKind.Handling);
    }
}
