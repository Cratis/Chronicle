// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_no_catch_up_job_starts : given.a_failing_partition_during_a_catch_up_walk
{
    async Task Establish()
    {
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(async _ =>
            {
                // The failed-key list can be read by another caller while Start is in flight.
                _skippedByWalk = await _observer.GetFailedPartitionKeys();
                return Result<JobId, StartJobError>.Failed(StartJobError.Unknown);
            });
        await _observer.CatchUp();
        await RetrySucceeds();
        await _observer.RunWatchdogAsync();
    }

    async Task Because()
    {
        Append(8UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
    }

    [Fact] void should_deliver_live_after_the_partition_recovers()
    {
        _skippedByWalk.ShouldContain((Key)Partition);
        _partitionCatchUps.ShouldBeEmpty();
        _deliveredToPartition.ShouldEqual([8UL]);
    }
}
