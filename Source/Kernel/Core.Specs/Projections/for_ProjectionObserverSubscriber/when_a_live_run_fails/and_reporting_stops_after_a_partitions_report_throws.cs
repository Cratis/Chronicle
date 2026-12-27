// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections.Engine;

using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_reporting_stops_after_a_partitions_report_throws : given.a_run_failing_at_its_third_event
{
    readonly SinkFailedPartition _accepted = new((Key)"accepted", 7UL);
    readonly SinkFailedPartition _notAccepted = new((Key)"not-accepted", 8UL);
    readonly SinkFailedPartition _notReached = new((Key)"not-reached", 9UL);

    void Establish() => _observer.PartitionFailed(_notAccepted.EventSourceId, _notAccepted.EventSequenceNumber, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling)
        .Returns(Task.FromException(new InvalidOperationException("observer unavailable")));

    protected override ProjectionEventContext HandleOnCachedPipeline(AppendedEvent @event)
    {
        var context = ContextFor(@event);
        if (@event == _thirdEvent)
        {
            context.AddFailedPartition(_accepted);
            context.AddFailedPartition(_notAccepted);
            context.AddFailedPartition(_notReached);
        }

        return context;
    }

    Task Because() => Deliver();

    [Fact] void should_return_only_the_failed_and_unattempted_reports() =>
        _cachedPipeline.Received(1).ReturnFailures(Arg.Is<IEnumerable<SinkFailedPartition>>(failures => failures.SequenceEqual(new SinkFailedPartition[] { _notAccepted, _notReached })));

    [Fact] async Task should_not_report_the_unattempted_failure_in_the_failed_delivery() =>
        await _observer.DidNotReceive().PartitionFailed(_notReached.EventSourceId, _notReached.EventSequenceNumber, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);
}
