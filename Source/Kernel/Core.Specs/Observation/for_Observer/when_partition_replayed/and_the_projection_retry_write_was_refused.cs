// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_the_projection_retry_write_was_refused : given.an_observer_with_replaying_partition
{
    static readonly EventType _failedType = new("failed-type", EventTypeGeneration.First);

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Projection, EventTypes = [_failedType] };
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 10UL, ["Replay the observer, or clear the failure to accept the read model as it is; the failure stays if the event could not be replayed."], string.Empty);
        _failedPartitionsStorage.State.Quarantine(_partition);
        GivenFailedEventAt(_partition, 10UL, _failedType);
        EventSequenceDoesNotHaveNextEvent(_lastHandledEventSequenceNumber);
    }

    async Task Because() => await _observer.PartitionReplayed(_partition, _lastHandledEventSequenceNumber, [_failedType]);

    [Fact] void should_keep_the_partition_quarantined() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeTrue();
}
