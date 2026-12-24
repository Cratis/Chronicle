// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_catch_up_holds_both_an_operator_and_an_automatic_recovery : given.an_exhausted_partition
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_start_one_recovery_that_overrides_the_attempt_limit(bool operatorAsksFirst)
    {
        var catchUp = JobId.New();
        await _observer.RegisterCatchingUpPartitions(catchUp, null, [(Key)Partition]);
        if (operatorAsksFirst) await AskAsOperator();
        await AskAutomatically();
        if (!operatorAsksFirst) await AskAsOperator();
        await _observer.CaughtUp(catchUp, 50UL, 50UL);
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();

        await _jobsManager.Received(1)
            .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Is<RetryFailedPartitionRequest>(_ => _.Key == (Key)Partition));
    }

    Task AskAsOperator() => _observer.TryStartRecoverJobForFailedPartition((Key)Partition);

    async Task AskAutomatically()
    {
        // An automatic retry is only remembered while the partition is not quarantined.
        FailedPartition.IsQuarantined = false;
        await _observer.ReceiveReminder(Observer.PartitionReminderName(FailedPartition.Id), default);
        FailedPartition.IsQuarantined = true;
    }
}
