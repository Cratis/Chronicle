// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_no_silo_finalizes_the_projection : given.a_replay_observer_job
{
    static readonly Key _failedPartition = "failed-partition";

    void Establish()
    {
        _stateStorage.State.LastHandledEventSequenceNumber = 42UL;
        _stateStorage.State.HandledAllEvents = true;
        _observer.GetFailedPartitionKeys().Returns([_failedPartition]);
        _replayServiceClient.EndReplayFor(Arg.Any<ObserverDetails>())
            .Returns(Task.FromException(new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.CouldNotGetReplayContext)));
    }

    async Task Because()
    {
        await _job.Start(_request);
        await _job.PrepareStepsForTesting(_request);
        await _job.CompleteForTesting();
    }

    [Fact] void should_not_resolve_failed_partitions() => _observer.DidNotReceive().ReplayedSuccessfullySince(
        Arg.Any<EventSequenceNumber>(), Arg.Any<IReadOnlyDictionary<Key, EventSequenceNumber>>(), Arg.Any<EventType[]>(), Arg.Any<DateTimeOffset>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_report_an_incomplete_replay() => _observer.Received(1).Replayed(42UL, Arg.Any<ulong?>(), Arg.Any<JobId>());
}
