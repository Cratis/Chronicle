// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// A round concludes behind the tail and routing prepares another catch-up. The queue then reports that it discarded event 2 of the
/// failed partition, which the concluded round did not read and event 3 already moved the cursor past.
/// </summary>
public class and_a_discard_is_reported_while_routing_catches_up_again : given.a_healthy_event_delivered_live_after_the_first_lap
{
    bool _routing;
    bool _reported;
    EventSequenceNumber _cursorWhenReported;

    async Task Because()
    {
        await ConcludeFirstLap();
        _log.Add((4, "healthy"));
        await _observer.CatchUp();
        var (job, request) = _started[^1];
        await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, [(Key)"healthy"]);
        _delivered.Add(4UL);

        // Appended after the round read the log, so routing has to catch up again.
        _log.Add((5, "healthy"));
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(async _ =>
        {
            if (_routing && !_reported && await _observer.IsPreparingCatchup())
            {
                _reported = true;
                _cursorWhenReported = _stateStorage.State.NextEventSequenceNumber;
                await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("failed", 2UL, 2UL)]);
            }

            return (IImmutableList<JobState>)ImmutableList<JobState>.Empty;
        });
        _eventSequence.GetTailSequenceNumber().Returns(_ =>
        {
            _routing = true;
            return (EventSequenceNumber)5UL;
        });
        var concluded = _started.Count;

        // Without a scanned position the round is followed by routing instead of the handoff to live delivery.
        await _observer.CaughtUp(job, 4UL, EventSequenceNumber.Unavailable);
        await RunStartedCatchUps(concluded);
    }

    [Fact] void should_report_the_discard_while_preparing() => _reported.ShouldBeTrue();
    [Fact] void should_have_moved_past_the_discarded_event() => _cursorWhenReported.ShouldEqual((EventSequenceNumber)5UL);
    [Fact] void should_deliver_every_healthy_event_once() => _delivered.ShouldEqual([3UL, 4UL, 5UL]);
}
