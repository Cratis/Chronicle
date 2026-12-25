// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition.when_completed;

public class and_the_sequence_has_not_reached_the_start_of_the_retry : given.a_retry_failed_partition_job
{
    void Establish()
    {
        _request = _request with { FromSequenceNumber = 43UL };
        _stateStorage.State.HandledAllEvents = true;
        _eventSequenceStorage.GetTailSequenceNumber(
                Arg.Any<IEnumerable<EventType>>(),
                Arg.Any<EventSourceId>(),
                Arg.Any<EventSourceType>(),
                Arg.Any<EventStreamId>(),
                Arg.Any<EventStreamType>())
            .Returns((EventSequenceNumber)42UL);
    }

    async Task Because() => await _job.Start(_request);

    [Fact] void should_not_report_the_start_position_as_handled() => _observer.DidNotReceive().FailedPartitionRecovered(Arg.Any<Key>(), (EventSequenceNumber)43UL, Arg.Any<EventSequenceNumber>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>(), Arg.Any<EventSequenceNumber>(), Arg.Any<Guid?>());
    [Fact] void should_clear_the_failure() => _observer.Received(1).FailedPartitionRecovered(_request.Key, Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>(), Arg.Any<EventSequenceNumber>(), Arg.Any<Guid?>());
    [Fact] void should_not_keep_the_partition_failed() => _observer.DidNotReceive().FailedPartitionNotRecovered(Arg.Any<Key>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>());
}
