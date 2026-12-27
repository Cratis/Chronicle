// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// The partition failed at event 2 and the queue reports that it discarded event 1. A catch-up leaves the failed
/// partition out, so only an earlier start of its retry can keep event 1 from being skipped.
/// </summary>
public class and_a_discard_below_the_retry_start_is_reported_while_routing_catches_up_again : given.a_healthy_event_delivered_live_after_the_first_lap
{
    bool _routing;
    bool _reported;
    EventSequenceNumber _cursorWhenReported;
    EventSequenceNumber _cursorAfterReport;

    protected override EventSequenceNumber FailedAt => 2UL;

    async Task Because()
    {
        await ConcludeFirstLap();
        _log.Add((4, "healthy"));
        await _observer.CatchUp();
        var (job, request) = _started[^1];
        await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, [(Key)"healthy"]);

        // Appended after the round read the log, so routing has to catch up again.
        _log.Add((5, "healthy"));
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(async _ =>
        {
            if (_routing && !_reported && await _observer.IsPreparingCatchup())
            {
                _reported = true;
                _cursorWhenReported = _stateStorage.State.NextEventSequenceNumber;
                await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("failed", 1UL, 1UL)]);
                _cursorAfterReport = _stateStorage.State.NextEventSequenceNumber;
            }

            return (IImmutableList<JobState>)ImmutableList<JobState>.Empty;
        });
        _eventSequence.GetTailSequenceNumber().Returns(_ =>
        {
            _routing = true;
            return (EventSequenceNumber)5UL;
        });

        // Without a scanned position the round is followed by routing instead of the handoff to live delivery.
        await _observer.CaughtUp(job, 4UL, EventSequenceNumber.Unavailable);
    }

    [Fact] void should_report_the_discard_while_preparing() => _reported.ShouldBeTrue();
    [Fact] void should_have_moved_past_the_discarded_event() => _cursorWhenReported.ShouldEqual((EventSequenceNumber)5UL);
    [Fact] void should_retry_from_the_discarded_event() => _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] void should_leave_the_cursor() => _cursorAfterReport.ShouldEqual((EventSequenceNumber)5UL);
}
