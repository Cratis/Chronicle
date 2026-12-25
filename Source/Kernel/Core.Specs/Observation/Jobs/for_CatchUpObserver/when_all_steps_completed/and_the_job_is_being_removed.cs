// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_all_steps_completed;

public class and_the_job_is_being_removed : given.a_catch_up_observer_job
{
    void Establish()
    {
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _observer.CaughtUp(Arg.Any<JobId>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>())
            .Returns(_ => Task.FromException(new TimeoutException()));
    }

    async Task Because()
    {
        await _job.Start(_request);
        _observer.ClearReceivedCalls();
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_not_report_again() => _observer.Received(1).CaughtUp(_jobId, Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>());
}
