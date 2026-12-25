// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_all_steps_completed;

/// <summary>
/// A report that cannot be delivered is left to the observer's watchdog instead of being retried without end.
/// </summary>
public class and_the_observer_never_takes_the_report : given.a_catch_up_observer_job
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
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_stop_after_the_last_attempt() => _observer.Received(CatchUpObserver.MaximumNotificationAttempts).CaughtUp(_jobId, Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>());
}
