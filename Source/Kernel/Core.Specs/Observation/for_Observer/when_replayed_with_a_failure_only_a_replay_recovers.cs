// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replayed_with_a_failure_only_a_replay_recovers : given.an_observer
{
    static readonly Key _partition = "failed-partition";
    static readonly EventType _first = new("first-type", EventTypeGeneration.First);
    static readonly EventType _second = new("second-type", EventTypeGeneration.First);

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [_first, _second] };
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, EventSequenceNumber.Unavailable, [Observer.LostCatchUpReason], string.Empty);
        _failedPartitionsStorage.State.Quarantine(_partition);
    }

    [Theory]
    [InlineData(true, true, true, false)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    public async Task should_only_clear_it_when_the_replay_covered_the_partition(bool everyEventType, bool handledThePartition, bool startedAfterTheFailure, bool staysFailed)
    {
        await _observer.ReplayedSuccessfullySince(
            42UL,
            new Dictionary<Key, EventSequenceNumber> { [handledThePartition ? _partition : "another-partition"] = 42UL },
            everyEventType ? [_first, _second] : [_first],
            DateTimeOffset.UtcNow.AddMinutes(startedAfterTheFailure ? 1 : -1));

        _failedPartitionsStorage.State.IsFailed(_partition).ShouldEqual(staysFailed);
    }
}
