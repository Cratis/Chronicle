// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

[PerFactSpecificationLifecycle]
public class and_a_retry_write_was_refused : given.an_observer
{
    static readonly Key _partition = "failed-partition";
    static readonly EventType _failedType = new("failed-type", EventTypeGeneration.First);

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [_failedType] };
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 10UL, ["Replay the observer, or clear the failure to accept the read model as it is; the failure stays if the event could not be replayed."], string.Empty);
        _failedPartitionsStorage.State.Quarantine(_partition);
    }

    [Theory]
    [InlineData("failed-partition", false)]
    [InlineData(null, true)]
    [InlineData("another-partition", true)]
    public async Task should_only_clear_the_failure_if_the_failed_event_was_replayed(string? eventPartition, bool staysFailed)
    {
        if (eventPartition is null)
        {
            _eventSequenceStorage.GetEventAt(10UL).Returns(Task.FromException<AppendedEvent>(new InvalidOperationException("Event is unavailable")));
        }
        else
        {
            GivenFailedEventAt(eventPartition, 10UL, _failedType);
        }

        await _observer.ReplayedSuccessfullySince(12UL, new Dictionary<Key, EventSequenceNumber> { [_partition] = 12UL }, [_failedType], DateTimeOffset.UtcNow.AddMinutes(1));

        _failedPartitionsStorage.State.IsFailed(_partition).ShouldEqual(staysFailed);
    }
}
