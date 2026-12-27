// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_a_catch_up_hold_arrives_during_a_replay_handover : an_observer_with_its_jobs
{
    bool _heldDuringTheRead;

    async Task Establish()
    {
        AllowReplay();
        _events.Append(42, partition.Value.ToString()!);
        ObserverHasMovedTo(42);
        await _observer.ReplayPartitionTo(partition, 42UL);
        await _observer.ReplayPartitionTo(partition, 43UL);
        _jobsManager.ClearReceivedCalls();
        ReadEventRanges(async () =>
        {
            ReadEventRanges();
            await _observer.RegisterCatchingUpPartitions([partition]);
            _heldDuringTheRead = true;
        });
    }

    Task Because() => _observer.PartitionReplayed(partition, 42UL);

    [Fact] void should_have_been_held_while_the_replay_completed() => _heldDuringTheRead.ShouldBeTrue();
    [Fact] void should_start_the_queued_replay() => StartedRequests<ReplayObserverPartitionRequest>().Count(_ => _.Key == partition && _.ToSequenceNumber == 43UL).ShouldEqual(1);
}
