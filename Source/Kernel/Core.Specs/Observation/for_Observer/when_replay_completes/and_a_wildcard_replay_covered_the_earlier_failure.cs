// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

public class and_a_wildcard_replay_covered_the_earlier_failure : given.an_observer
{
    static readonly Key _partition = "failed-partition";
    static readonly EventType _latestType = new("latest-type", EventTypeGeneration.First);
    readonly JobId _replayJobId = JobId.New();

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1, SubscribesToAllEvents = true };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 8UL, ["first failure"], string.Empty);
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 12UL, ["later failure"], string.Empty);
        GivenFailedEventAt(_partition, 12UL, _latestType);
        _jobStorage.GetJob(_replayJobId).Returns(Task.FromResult<Catch<JobState, JobError>>(new JobState
        {
            Id = _replayJobId,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, []) { ReaderScope = ObserverReaderScope.Wildcard }
        }));
    }

    Task Because() => _observer.ReplayedSuccessfullySince(
        42UL,
        new Dictionary<Key, EventSequenceNumber> { [_partition] = 42UL },
        [],
        DateTimeOffset.UtcNow,
        null,
        _replayJobId);

    [Fact] void should_clear_the_failure_after_replaying_the_partition() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
}
