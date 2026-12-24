// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_selected_types_only_cover_the_last_of_two_failures : given.an_observer_with_replaying_partition
{
    static readonly EventType _firstType = new("first-type", EventTypeGeneration.First);
    static readonly EventType _lastType = new("last-type", EventTypeGeneration.First);

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [_firstType, _lastType] };
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 10UL, ["first"], string.Empty);
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 12UL, ["last"], string.Empty);
        GivenFailedEventAt(_partition, 12UL, _lastType);
        EventSequenceDoesNotHaveNextEvent(_lastHandledEventSequenceNumber);
    }

    Task Because() => _observer.PartitionReplayed(_partition, _lastHandledEventSequenceNumber, [_lastType]);

    [Fact] void should_keep_the_partition_failed_from_the_earlier_event() => _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(10));
}
