// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_a_full_replay_ended_before_the_failed_event : given.an_observer_with_replaying_partition
{
    static readonly EventType _replayedType = new("d9a13e10-21a4-4cfc-896e-fda8dfeb79bb", EventTypeGeneration.First);

    void Establish()
    {
        _failedPartitionsStorage.State.AddFailedPartition(_partition, 50UL);
        GivenFailedEventAt(_partition, 50UL, _replayedType);
        EventSequenceDoesNotHaveNextEvent(_lastHandledEventSequenceNumber);
    }

    async Task Because() => await _observer.PartitionReplayed(_partition, _lastHandledEventSequenceNumber, [_replayedType]);

    [Fact] void should_keep_the_partition_failed() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeTrue();
}
