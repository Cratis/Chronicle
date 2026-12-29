// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs.given;

/// <summary>
/// An observer that is owed a replay no job owns, after three replays failed one after the other. The third one failed a minute ago,
/// so the next replay is due in another minute.
/// </summary>
public class a_replaying_observer_whose_replays_failed : an_observer_with_client_owned_subscription
{
    protected const string Refusal = "The server refused the new name.";
    protected readonly RecordingObserverLogger _logs = new();
    protected DateTimeOffset _now;
    protected DateTimeOffset _nextReplay;

    protected IEnumerable<string> Errors => _logs.Entries.Where(_ => _.Level == LogLevel.Error).Select(_ => _.Message);

    protected override ILogger<Observer> CreateLogger() => _logs;

    void Establish()
    {
        _now = DateTimeOffset.UtcNow;
        _nextReplay = _now.AddMinutes(1);
        _connectedClientsGrain.IsConnected(_connectedClient.ConnectionId).Returns(Task.FromResult(true));
        OwesReplay();

        var failed = ImmutableList.Create(FailedReplay(29), FailedReplay(15), FailedReplay(1));
        _jobStorage.GetJobs(Arg.Is<JobQuery>(query => query != null && query.Statuses.Contains(JobStatus.Failed)))
            .Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(failed)));
        _jobsManager.ClearReceivedCalls();
    }

    protected void OwesReplay()
    {
        _observer.StalledJobsTimeProvider = new Clock(() => _now);
        _stateStorage.State = _stateStorage.State with { IsReplaying = true, RunningState = ObserverRunningState.Replaying };
    }

    protected Task ShouldHaveStartedReplays(int count) => _jobsManager.Received(count).Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());

    JobState FailedReplay(int minutesAgo) => new()
    {
        Id = JobId.New(),
        Status = JobStatus.Failed,
        Created = _now.AddMinutes(-minutesAgo - 10),
        StatusChanges = [new JobStatusChanged { Status = JobStatus.Failed, Occurred = _now.AddMinutes(-minutesAgo), ExceptionMessages = [Refusal] }],
        Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, [event_type])
    };

    sealed class Clock(Func<DateTimeOffset> now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now();
    }
}
