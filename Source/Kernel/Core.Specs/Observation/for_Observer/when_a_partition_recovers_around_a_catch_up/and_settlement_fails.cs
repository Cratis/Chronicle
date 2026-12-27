// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

[PerFactSpecificationLifecycle]
public class and_settlement_fails : given.a_failing_partition_during_a_catch_up_walk
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_leave_recovery_at_the_first_unsettled_event(bool lookupFails)
    {
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        if (lookupFails)
        {
            _eventSequence.GetNextSequenceNumberGreaterOrEqualTo((EventSequenceNumber)8UL, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)Partition)
                .Returns(GetSequenceNumberError.StorageError);
        }
        else
        {
            _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
                .Returns(Result<JobId, StartJobError>.Failed(StartJobError.Unknown));
        }

        await ConcludeWalk();

        var failure = Assert.Single(_failedPartitionsStorage.State.Partitions);
        failure.Partition.ShouldEqual((Key)Partition);
        failure.EffectiveRetryStart.ShouldEqual((EventSequenceNumber)8UL);
    }
}
