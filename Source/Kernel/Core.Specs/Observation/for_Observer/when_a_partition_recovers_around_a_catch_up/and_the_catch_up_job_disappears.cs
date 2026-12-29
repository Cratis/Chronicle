// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_catch_up_job_disappears : given.a_failing_partition_during_a_catch_up_walk
{
    async Task Establish()
    {
        await StartWalk();
        await RetrySucceeds();
        _jobStorage.GetJob(_walks[0].Job).Returns(JobError.NotFound);
    }

    async Task Because()
    {
        await _observer.HasOutstandingCatchUpWalk();
        _observer.ResumeLiveDeliveryAfterWalk();
        Append(8UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
    }

    [Fact] void should_release_live_delivery_for_the_partition() => _deliveredToPartition.ShouldEqual([8UL]);
}
