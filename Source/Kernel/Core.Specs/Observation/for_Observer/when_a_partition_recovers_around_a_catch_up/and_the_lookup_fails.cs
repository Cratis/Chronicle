// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_lookup_fails : given.a_failing_partition_during_a_catch_up_walk
{
    async Task Establish()
    {
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo((EventSequenceNumber)8UL, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)Partition)
            .Returns(GetSequenceNumberError.StorageError);
    }

    Task Because() => ConcludeWalk();

    [Fact] void should_leave_recovery_at_the_first_unsettled_event()
    {
        var failure = Assert.Single(_failedPartitionsStorage.State.Partitions);
        failure.Partition.ShouldEqual((Key)Partition);
        failure.EffectiveRetryStart.ShouldEqual((EventSequenceNumber)8UL);
    }
}
