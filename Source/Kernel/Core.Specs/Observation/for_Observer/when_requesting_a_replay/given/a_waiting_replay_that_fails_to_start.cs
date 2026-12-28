// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay.given;

public class a_waiting_replay_that_fails_to_start : an_unsubscribed_projection
{
    DateTimeOffset _now = DateTimeOffset.UnixEpoch;
    int _startsWhenSubscribed;

    protected int StartsSinceSubscribing => StartedReplays - _startsWhenSubscribed;

    protected void AdvanceTime(TimeSpan elapsed) => _now += elapsed;

    async Task Establish()
    {
        _observer.StalledJobsTimeProvider = new Clock(() => _now);
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown)));
        await _observer.RequestReplay();
        await Subscribe();
        _startsWhenSubscribed = StartedReplays;
    }

    sealed class Clock(Func<DateTimeOffset> utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow();
    }
}
