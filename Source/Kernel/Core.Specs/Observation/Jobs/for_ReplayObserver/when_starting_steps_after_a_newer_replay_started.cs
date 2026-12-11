// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_starting_steps_after_a_newer_replay_started : given.a_running_reactor_replay
{
    static readonly JobId _olderReplay = JobId.New();
    static readonly JobId _newerReplay = JobId.New();

    protected override IEnumerable<JobState> OtherJobsForObserver =>
    [
        new()
        {
            Id = _olderReplay,
            Created = DateTimeOffset.UtcNow.AddHours(-1),
            Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, [])
        },
        new()
        {
            Id = _newerReplay,
            Created = DateTimeOffset.UtcNow.AddHours(1),
            Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, [])
        }
    ];

    [Fact] async Task should_delete_the_older_replay() => await _jobsManager.Received(1).Delete(_olderReplay);
    [Fact] async Task should_keep_the_newer_replay() => await _jobsManager.DidNotReceive().Delete(_newerReplay);
}
