// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Microsoft.Extensions.Hosting;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_all_steps_completed;

public class and_the_silo_stops_before_the_next_attempt : given.a_catch_up_observer_job
{
    readonly CancellationTokenSource _stopping = new();

    void Establish()
    {
        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.ApplicationStopping.Returns(_stopping.Token);
        _silo.AddService(lifetime);

        // Long enough that only the stop can end the wait.
        _job.NotificationRetryDelay = TimeSpan.FromMinutes(10);
        _observer.CaughtUp(Arg.Any<JobId>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>())
            .Returns(_ => Task.FromException(new TimeoutException()));
    }

    async Task Because()
    {
        await _job.Start(_request);
        _observer.ClearReceivedCalls();
        await _job.CompleteForTesting();
        await _stopping.CancelAsync();
        await _job.CompletionNotification.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    void Destroy() => _stopping.Dispose();

    [Fact] void should_not_report_again() => _observer.Received(1).CaughtUp(_jobId, Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>());
}
