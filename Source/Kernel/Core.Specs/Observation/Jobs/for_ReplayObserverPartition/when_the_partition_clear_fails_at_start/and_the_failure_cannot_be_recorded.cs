// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition.when_the_partition_clear_fails_at_start;

public class and_the_failure_cannot_be_recorded : given.a_partition_replay_job_with_a_prepared_step
{
    bool _started;

    void Establish() =>
        _replayStateServiceClient.BeginReplayPartitionFor(Arg.Any<ObserverDetails>(), _request.Key).Returns(_ =>
        {
            _job.FailWritesForTesting = true;
            return Task.CompletedTask;
        });

    async Task Because()
    {
        _started = (await _job.Start(_request)).IsSuccess;
        await _job.CompletionNotification;
    }

    [Fact] void should_not_start() => _started.ShouldBeFalse();
    [Fact] async Task should_not_start_the_prepared_step() => await _step.DidNotReceive().Start(Arg.Any<GrainId>());
    [Fact] void should_leave_the_partition_with_the_job_that_recovery_can_resume() => _observer.ReceivedCalls().ShouldBeEmpty();
}
