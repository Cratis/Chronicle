// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_a_reducer_sweep_lost_its_window : given.a_replay_observer_job
{
    bool _retries;

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reducer };
        _stateStorage.State.Progress.TotalSteps = 1;
    }

    async Task Because()
    {
        await _job.Start(_request);
        var lost = JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(new HandleEventsForPartitionResult((EventSequenceNumber)2UL), new BulkWindowLost()));
        _retries = _job.ShouldRetryStepForTesting(JobStepId.New(), lost, 1);
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_not_run_the_step_again_from_the_saved_position() => _retries.ShouldBeFalse();
    [Fact] void should_abandon_the_replay() => _replayServiceClient.Received(1).AbandonReplayFor(Arg.Is<ObserverDetails>(_ => _.Type == ObserverType.Reducer));
    [Fact] void should_not_promote_the_rebuilt_read_model() => _replayServiceClient.DidNotReceive().EndReplayFor(Arg.Any<ObserverDetails>());
}
