// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_partition_recovers_while_a_catch_up_reads_the_tail : an_observer_with_its_jobs
{
    static readonly EventSequenceNumber _lastRecovered = 43UL;
    bool _recoveredDuringTheRead;

    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        await PartitionHasFailedAt(42);
        _events.Append(_lastRecovered.Value, partition.Value.ToString()!);
        await _observer.TryStartRecoverJobForFailedPartition(partition);
        var request = StartedRequests<RetryFailedPartitionRequest>().Single();
        _jobsManager.ClearReceivedCalls();
        _eventSequence.GetTailSequenceNumber().Returns(async _ =>
        {
            // The admission of the catch-up reads the tail as well, before the jobs are looked up. The start is only chosen after the lookup.
            if (!_recoveredDuringTheRead && _jobsManager.ReceivedCalls().Any())
            {
                _recoveredDuringTheRead = true;
                await _observer.FailedPartitionRecovered(partition, _lastRecovered, _lastRecovered, request.EpisodeId, request.DeferralId, request.FromSequenceNumber, request.RecoveryToken);
            }

            return _events.Tail;
        });
    }

    Task Because() => _observer.CatchUp();

    [Fact] void should_have_recovered_during_the_read() => _recoveredDuringTheRead.ShouldBeTrue();
    [Fact] void should_start_after_what_the_partition_recovered() => StartedRequests<CatchUpObserverRequest>().Single().FromEventSequenceNumber.ShouldEqual(_lastRecovered.Next());
}
