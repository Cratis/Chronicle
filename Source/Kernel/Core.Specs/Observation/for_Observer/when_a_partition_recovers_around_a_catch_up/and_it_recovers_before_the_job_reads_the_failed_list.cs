// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>
/// The retry succeeds after the catch-up has started from event 5 and before its job has read which partitions to leave out.
/// </summary>
public class and_it_recovers_before_the_job_reads_the_failed_list : an_observer_behind_with_recorded_catch_up_jobs
{
    const string Partition = "recovering";
    IEnumerable<Key> _skippedByJob = [];
    bool _failedBeforeRecovery;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL, LastHandledEventSequenceNumber = 4UL };
        await _observer.PartitionFailed((Key)Partition, 5UL, ["Failed"], "Stack");
        _starting = async _ =>
        {
            _failedBeforeRecovery = (await _observer.GetFailedPartitionKeys()).Contains((Key)Partition);
            await _observer.FailedPartitionRecovered((Key)Partition, 7UL, 7UL);
            _skippedByJob = await _observer.GetFailedPartitionKeys();
        };
    }

    void Because() => _turns.Complete(CatchUp());

    [Fact] void should_have_started_while_the_partition_was_failing() => _failedBeforeRecovery.ShouldBeTrue();
    [Fact] void should_start_before_the_events_the_retry_handled() => _started[0].Request.FromEventSequenceNumber.ShouldEqual((EventSequenceNumber)5UL);
    [Fact] void should_not_walk_the_recovered_partition_again() => _skippedByJob.ShouldContain((Key)Partition);
}
