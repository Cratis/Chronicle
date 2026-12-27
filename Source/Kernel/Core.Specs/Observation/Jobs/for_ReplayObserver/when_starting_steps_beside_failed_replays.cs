// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_starting_steps_beside_failed_replays : given.a_running_reactor_replay
{
    static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    static readonly JobId[] _failed = [.. Enumerable.Range(0, 9).Select(_ => JobId.New())];

    protected override ulong? OwnershipEpoch => 20;

    protected override IEnumerable<JobState> OtherJobsForObserver => _failed.Select((id, index) => new JobState
    {
        Id = id,
        Status = JobStatus.Failed,
        Created = _now.AddHours(-index - 1),
        StatusChanges = [new JobStatusChanged { Status = JobStatus.Failed, Occurred = _now.AddHours(-index - 1).AddMinutes(10) }],
        Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, []) { OwnershipEpoch = (ulong)(10 - index) }
    });

    [Fact] async Task should_keep_the_last_failed_replay() => await _jobsManager.DidNotReceive().Delete(_failed[0]);
    [Fact] async Task should_keep_as_many_as_reach_the_longest_pause() => await _jobsManager.DidNotReceive().Delete(_failed[7]);
    [Fact] async Task should_delete_the_ones_before_them() => await _jobsManager.Received(1).Delete(_failed[8]);
}
