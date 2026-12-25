// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

/// <summary>
/// The later replay can end without reporting, so its start has to be stored before it can write anything.
/// </summary>
public class and_a_later_replay_is_started : given.a_reducer_partition_whose_replay_can_report_again
{
    bool _startWasStored;
    bool _startWasStoredBeforeTheJob;

    void Establish() => _eventStoreNamespaceStorage.FailedPartitions
        .When(_ => _.Save(_observerId, Arg.Any<FailedPartitions>()))
        .Do(call => _startWasStored |= call.Arg<FailedPartitions>().Partitions.Any(_ => _.LastAttempt.Messages.SequenceEqual([Observer.ReplayStartedReason])));

    async Task Because() => await StartLaterReplay(replacesReadModel: false);

    protected override void OnStarting(ReplayObserverPartitionRequest request)
    {
        base.OnStarting(request);
        _startWasStoredBeforeTheJob = _startWasStored;
    }

    [Fact] void should_store_the_start_before_the_job_is_started() => _startWasStoredBeforeTheJob.ShouldBeTrue();
}
