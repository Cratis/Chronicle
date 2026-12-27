// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_starting_steps_beside_ended_replays : given.a_running_reactor_replay
{
    static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    static readonly JobId[] _ended = [.. Enumerable.Range(0, 9).Select(_ => JobId.New())];

    protected override ulong? OwnershipEpoch => 20;

    protected override IEnumerable<JobState> OtherJobsForObserver => _ended.Select((id, index) => new JobState
    {
        Id = id,
        Status = StatusOf(index),
        Created = _now.AddHours(-index - 1),
        StatusChanges = [new JobStatusChanged { Status = StatusOf(index), Occurred = _now.AddHours(-index - 1).AddMinutes(10) }],
        Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, []) { OwnershipEpoch = (ulong)(10 - index) }
    });

    // A replay that succeeded among them is what says that the read model of an earlier one is no longer in place.
    static JobStatus StatusOf(int index) => index == 4 ? JobStatus.CompletedSuccessfully : JobStatus.Failed;

    [Fact] async Task should_keep_them() => await _jobsManager.DidNotReceive().Delete(Arg.Any<JobId>());
}
