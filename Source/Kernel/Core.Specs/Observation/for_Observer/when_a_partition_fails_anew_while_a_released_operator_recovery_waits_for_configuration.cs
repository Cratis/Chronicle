// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_partition_fails_anew_while_a_released_operator_recovery_waits_for_configuration : given.an_exhausted_partition
{
    FailedPartition _newFailure;
    int _configurationReads;

    async Task Establish()
    {
        var catchUp = JobId.New();
        await _observer.RegisterCatchingUpPartitions(catchUp, null, [(Key)Partition]);
        await _observer.TryStartRecoverJobForFailedPartition((Key)Partition);
        await _observer.CaughtUp(catchUp, 50UL, 50UL);

        // The first read is the recovery turn's own, the second is the operator's retry of the failure it picked.
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(async _ =>
        {
            if (++_configurationReads == 2) await FailAnew();
            return _observersConfig;
        });
    }

    async Task Because()
    {
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_have_failed_anew() => _newFailure.ShouldNotBeNull();

    [Fact]
    void should_not_start_a_recovery() => _jobsManager.DidNotReceive()
        .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());

    [Fact] void should_keep_the_new_failure_quarantined() => _newFailure.IsQuarantined.ShouldBeTrue();

    async Task FailAnew()
    {
        await _observer.FailedPartitionRecovered((Key)Partition, LastFailedSequenceNumber);
        do
        {
            _newFailure = _failedPartitionsState.RegisterAttempt((Key)Partition, LastFailedSequenceNumber, ["failed anew"], string.Empty);
        }
        while (_newFailure.AttemptsInCurrentBudget < AttemptsInBudget);
        _failedPartitionsState.Quarantine((Key)Partition);
    }
}
