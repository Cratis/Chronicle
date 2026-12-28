// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition.when_completed;

/// <summary>
/// A bounded retry that read nothing in its range while the next matching event lies past the bound: that event belongs
/// to catch-up, so the failure clears instead of staying failed and repeating the same empty retry.
/// </summary>
public class and_the_next_event_is_past_the_replay_bound : given.a_retry_failed_partition_job
{
    void Establish()
    {
        _request = _request with { FromSequenceNumber = 42UL, ReplayUpTo = 50UL };
        _stateStorage.State.HandledAllEvents = true;
        _eventSequenceStorage.GetNextSequenceNumberGreaterOrEqualThan(
                Arg.Any<EventSequenceNumber>(),
                Arg.Any<IEnumerable<EventType>?>(),
                Arg.Any<EventSourceId?>())
            .Returns((EventSequenceNumber)51UL);
    }

    async Task Because() => await _job.Start(_request);

    [Fact] void should_clear_the_failure() => _observer.Received(1).FailedPartitionRecovered(_request.Key, _request.FromSequenceNumber, EventSequenceNumber.Unavailable, retryStart: _request.FromSequenceNumber);
    [Fact] void should_not_schedule_another_retry() => _observer.DidNotReceive().FailedPartitionNotRecovered(Arg.Any<Key>());
}
