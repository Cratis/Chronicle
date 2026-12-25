// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_all_steps_completed;

/// <summary>
/// The report was fired and forgotten, so a single failed call left the observer waiting for a catch-up that had concluded.
/// </summary>
public class and_the_observer_does_not_take_the_report_at_first : given.a_catch_up_observer_job
{
    int _calls;

    void Establish()
    {
        _stateStorage.State.LastHandledEventSequenceNumber = 3UL;
        _stateStorage.State.LastScannedEventSequenceNumber = 7UL;
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _observer.CaughtUp(Arg.Any<JobId>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>()).Returns(_ => ++_calls == 1
            ? Task.FromException(new TimeoutException())
            : Task.CompletedTask);
    }

    async Task Because()
    {
        await _job.Start(_request);
        _stateStorage.State.Progress.TotalSteps = 2;
        _stateStorage.State.Progress.SuccessfulSteps = 2;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_report_the_same_position_again() => _observer.Received(2).CaughtUp(_jobId, (EventSequenceNumber)3UL, (EventSequenceNumber)7UL);
}
