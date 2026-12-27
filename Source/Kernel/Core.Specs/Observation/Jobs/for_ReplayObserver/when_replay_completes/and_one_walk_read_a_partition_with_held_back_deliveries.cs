// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

/// <summary>
/// One walk reads every partition, so the observer must learn that it covered the partition it holds a delivery back for (#7336).
/// </summary>
public class and_one_walk_read_a_partition_with_held_back_deliveries : given.a_replay_observer_job
{
    static readonly EventSequenceNumber _lastHandled = 42UL;
    static readonly Key _partition = "held-back";

    void Establish()
    {
        _stateStorage.State.LastHandledEventSequenceNumber = _lastHandled;
        _stateStorage.State.HandledAllEvents = true;
        _observer.GetFailedPartitionKeys().Returns([]);
        _observer.GetState().Returns(ObserverState.Empty with { HeldBackDeliveries = [new HeldBackPartition(_partition, 7UL, 7UL)] });
    }

    async Task Because()
    {
        await _job.Start(_request);
        await _job.PrepareStepsForTesting(_request);
        await _job.CompleteForTesting();
    }

    [Fact] void should_report_the_partition_as_covered() => _observer.Received(1).ReplayedSuccessfullySince(
        _lastHandled, Arg.Is<IReadOnlyDictionary<Key, EventSequenceNumber>>(_ => _.Count == 1 && _[_partition] == _lastHandled), Arg.Any<EventType[]>(), Arg.Any<DateTimeOffset>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
}
