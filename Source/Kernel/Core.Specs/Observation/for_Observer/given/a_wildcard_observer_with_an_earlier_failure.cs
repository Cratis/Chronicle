// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class a_wildcard_observer_with_an_earlier_failure : an_observer
{
    static readonly Key _partition = "failed-partition";
    readonly JobId _replayJobId = JobId.New();

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1, SubscribesToAllEvents = true };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 8UL, ["first failure"], string.Empty);
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 12UL, ["later failure"], string.Empty);
        GivenFailedEventAt(_partition, 12UL, new EventType("latest-type", EventTypeGeneration.First));
    }

    protected void GivenReplayRequest(IJobRequest request) =>
        _jobStorage.GetJob(_replayJobId).Returns(Task.FromResult<Catch<JobState, Cratis.Choreography.Storage.Jobs.JobError>>(new JobState { Id = _replayJobId, Request = request }));

    protected Task CompleteReplay() => _observer.ReplayedSuccessfullySince(
        42UL,
        new Dictionary<Key, EventSequenceNumber> { [_partition] = 42UL },
        [],
        DateTimeOffset.UtcNow,
        null,
        _replayJobId);
}
