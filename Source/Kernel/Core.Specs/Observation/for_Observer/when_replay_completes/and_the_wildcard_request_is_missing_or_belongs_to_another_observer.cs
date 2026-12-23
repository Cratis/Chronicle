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

public class and_the_wildcard_request_is_missing_or_belongs_to_another_observer : given.an_observer
{
    static readonly Key _partition = "failed-partition";

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1, SubscribesToAllEvents = true };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 8UL, ["first failure"], string.Empty);
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 12UL, ["later failure"], string.Empty);
        GivenFailedEventAt(_partition, 12UL, new EventType("failed-event-type", EventTypeGeneration.First));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_retain_the_earlier_failure(bool requestBelongsToAnotherObserver)
    {
        var replayJobId = JobId.New();
        var job = new JobState
        {
            Id = replayJobId,
            Request = requestBelongsToAnotherObserver
                ? new ReplayObserverRequest(
                    _observerKey with { ObserverId = "another-observer" },
                    ObserverType.Projection,
                    [])
                {
                    ReaderScope = ObserverReaderScope.Wildcard
                }
                : null!
        };
        _jobStorage.GetJob(replayJobId).Returns(Task.FromResult<Catch<JobState, JobError>>(job));

        await _observer.ReplayedSuccessfullySince(
            42UL,
            new Dictionary<Key, EventSequenceNumber> { [_partition] = 42UL },
            [],
            DateTimeOffset.UtcNow,
            null,
            replayJobId);

        _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(8));
    }
}
