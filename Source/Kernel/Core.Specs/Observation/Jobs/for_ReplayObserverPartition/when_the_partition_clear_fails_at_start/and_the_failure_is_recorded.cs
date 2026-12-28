// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition.when_the_partition_clear_fails_at_start;

public class and_the_failure_is_recorded : given.a_partition_replay_job_with_a_prepared_step
{
    bool _started;

    void Establish() =>
        _replayStateServiceClient.BeginReplayPartitionFor(Arg.Any<ObserverDetails>(), _request.Key).Returns(Task.FromException(new InvalidOperationException("injected")));

    async Task Because()
    {
        _started = (await _job.Start(_request)).IsSuccess;
        await _job.CompletionNotification;
    }

    [Fact] void should_not_start() => _started.ShouldBeFalse();
    [Fact] void should_fail_the_job() => _stateStorage.State.Status.ShouldEqual(JobStatus.Failed);
    [Fact] async Task should_not_start_the_prepared_step() => await _step.DidNotReceive().Start(Arg.Any<GrainId>());
    [Fact] async Task should_release_the_partition_without_claiming_progress() => await _observer.Received(1).ReleaseRefusedPartitionReplay(_request.Key, _request.HeldBackFrom);
    [Fact] void should_only_release_the_partition() => _observer.ReceivedCalls().Select(call => call.GetMethodInfo().Name).ShouldContainOnly(nameof(IObserver.ReleaseRefusedPartitionReplay));
}
