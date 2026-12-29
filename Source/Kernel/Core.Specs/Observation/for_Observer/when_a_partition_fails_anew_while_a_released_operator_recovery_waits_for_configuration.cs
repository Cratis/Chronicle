// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_partition_fails_anew_while_a_released_operator_recovery_waits_for_configuration : given.an_exhausted_partition
{
    FailedPartition? _newFailure;
    int _configurationReads;

    async Task Establish()
    {
        var catchUp = JobId.New();
        await _observer.RegisterCatchingUpPartitions(catchUp, null, [(Key)Partition]);
        await _observer.TryStartRecoverJobForFailedPartition((Key)Partition);
        await _observer.CaughtUp(catchUp, 50UL, 50UL);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task should_leave_the_new_failure_alone(int failsAnewAtRead)
    {
        // The scheduled alert report reads the configuration first, then the recovery turn, then the operator's retry of
        // the failure that turn picked.
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(_ =>
        {
            if (++_configurationReads == failsAnewAtRead) FailAnew();
            return _observersConfig;
        });

        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();

        _newFailure.ShouldNotBeNull();
        _newFailure!.IsQuarantined.ShouldBeTrue();
        await _jobsManager.DidNotReceive()
            .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
    }

    void FailAnew()
    {
        _failedPartitionsState.Remove((Key)Partition);
        do
        {
            _newFailure = _failedPartitionsState.RegisterAttempt((Key)Partition, LastFailedSequenceNumber, ["failed anew"], string.Empty);
        }
        while (_newFailure.AttemptsInCurrentBudget < AttemptsInBudget);
        _failedPartitionsState.Quarantine((Key)Partition);
    }
}
