// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections.Engine;
using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

/// <summary>A failed write of another partition is reported once, and failing to record it does not change the outcome of this one.</summary>
public class and_recording_a_failed_write_throws : given.a_run_failing_at_its_third_event
{
    void Establish() => _observer.PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>())
        .Returns(Task.FromException(new InvalidOperationException("observer unavailable")));

    protected override ProjectionEventContext HandleOnCachedPipeline(AppendedEvent @event)
    {
        var context = ContextFor(@event);
        if (@event == _thirdEvent)
        {
            context.AddFailedPartition(new FailedPartition(_partition, 2UL));
            context.AddFailedPartition(new FailedPartition(_otherPartition, 7UL));
        }

        return context;
    }

    Task Because() => Deliver();

    [Fact] void should_still_fail_at_the_failed_write() => _result.FailedAt.ShouldEqual((EventSequenceNumber)2UL);
    [Fact] void should_only_count_events_before_the_failed_write() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] async Task should_report_the_other_partitions_failure_once() => await _observer.Received(1).PartitionFailed(_otherPartition, (EventSequenceNumber)7UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);
}
