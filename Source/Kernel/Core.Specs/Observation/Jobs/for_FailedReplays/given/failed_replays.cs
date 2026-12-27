// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_FailedReplays.given;

public class failed_replays : Specification
{
    protected static readonly DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    protected static readonly ObserverKey _observerKey = new("observer-id", "event-store", "namespace", EventSequenceId.Log);
    protected static readonly ObserverKey _otherObserverKey = new("other-observer-id", "event-store", "namespace", EventSequenceId.Log);
    protected List<JobState> _jobs = [];
    private protected FailedReplays _result;

    protected static JobState Replay(DateTimeOffset started, DateTimeOffset ended, ObserverKey observerKey, JobStatus status = JobStatus.Failed) => new()
    {
        Id = JobId.New(),
        Status = status,
        Created = started,
        StatusChanges = [new JobStatusChanged { Status = status, Occurred = ended, ExceptionMessages = [$"Failed at {ended.Hour}"] }],
        Request = new ReplayObserverRequest(observerKey, ObserverType.Projection, [])
    };
}
