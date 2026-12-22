// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_cancellation_was_already_recorded : given.a_replay_observer_job
{
    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
    }

    async Task Because()
    {
        await _job.Start(_request);
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] async Task should_notify_the_observer_of_the_cancellation_each_time() => await _observer.Received(2).ReplayCancelled(Arg.Any<ulong?>(), _jobId);
    [Fact] void should_not_report_replayed() => _observer.DidNotReceive().Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
}
