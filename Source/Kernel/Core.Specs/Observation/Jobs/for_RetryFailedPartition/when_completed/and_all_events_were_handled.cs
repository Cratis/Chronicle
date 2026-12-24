// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition.when_completed;

public class and_all_events_were_handled : given.a_retry_failed_partition_job
{
    static readonly EventSequenceNumber _lastHandled = 42UL;
    readonly Guid _recoveryToken = Guid.NewGuid();

    void Establish()
    {
        _request = _request with { RecoveryToken = _recoveryToken };
        _stateStorage.State.LastHandledEventSequenceNumber = _lastHandled;
        _stateStorage.State.HandledAllEvents = true;
    }

    async Task Because() => await _job.Start(_request);

    [Fact] void should_report_the_recovery_with_its_own_start_and_token() => _observer.Received(1).FailedPartitionRecovered((Key)"some-partition", _lastHandled, Arg.Any<EventSequenceNumber>(), null, null, _request.FromSequenceNumber, _recoveryToken);
    [Fact] void should_not_call_failed_partition_partially_recovered() => _observer.DidNotReceive().FailedPartitionPartiallyRecovered(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>());
}
