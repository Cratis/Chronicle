// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition.when_completed;

public class and_the_tail_of_the_sequence_cannot_be_read : given.a_retry_failed_partition_job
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
            .ThrowsAsync(new TimeoutException());
    }

    async Task Because() => await _job.Start(_request);

    [Fact] void should_clear_the_failure_without_claiming_an_event() => _observer.Received(1).FailedPartitionRecovered(_request.Key, EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable, _request.EpisodeId, _request.DeferralId, _request.FromSequenceNumber, _request.RecoveryToken);
    [Fact] void should_not_keep_the_partition_failed() => _observer.DidNotReceiveWithAnyArgs().FailedPartitionNotRecovered(default!);
}
