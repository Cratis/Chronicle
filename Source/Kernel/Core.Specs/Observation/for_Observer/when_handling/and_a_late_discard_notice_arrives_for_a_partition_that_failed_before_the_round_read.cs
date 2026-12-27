// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The partition failed after the catch-up was stamped and before its reader asked which partitions to leave out, so the reader skipped the discarded event.
/// </summary>
public class and_a_late_discard_notice_arrives_for_a_partition_that_failed_before_the_round_read : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)9UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL };
        await _observer.CatchUp();
        await _observer.PartitionFailed("Q", 7UL, ["failed"], string.Empty);
        await _observer.GetFailedPartitionKeys();
        await _observer.CaughtUp(JobId.NotSet, 9UL, 9UL);
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);

    [Fact] void should_retry_from_the_discarded_event() => _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual((EventSequenceNumber)5UL);
}
