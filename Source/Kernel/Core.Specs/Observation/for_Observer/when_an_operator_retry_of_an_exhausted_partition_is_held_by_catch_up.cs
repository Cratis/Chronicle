// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_an_operator_retry_of_an_exhausted_partition_is_held_by_catch_up : given.an_exhausted_partition
{
    bool _quarantinedWhileHeld;

    async Task Because()
    {
        var catchUp = JobId.New();
        await _observer.RegisterCatchingUpPartitions(catchUp, null, [(Key)Partition]);
        await _observer.TryStartRecoverJobForFailedPartition((Key)Partition);
        _quarantinedWhileHeld = FailedPartition.IsQuarantined;
        await _observer.CaughtUp(catchUp, 50UL, 50UL);
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_keep_the_quarantine_while_held() => _quarantinedWhileHeld.ShouldBeTrue();
    [Fact] void should_start_the_recovery_once_released() => _jobsManager.Received(1)
        .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Is<RetryFailedPartitionRequest>(_ =>
            _.Key == (Key)Partition && _.FromSequenceNumber == LastFailedSequenceNumber));
    [Fact] void should_release_the_quarantine() => FailedPartition.IsQuarantined.ShouldBeFalse();
}
