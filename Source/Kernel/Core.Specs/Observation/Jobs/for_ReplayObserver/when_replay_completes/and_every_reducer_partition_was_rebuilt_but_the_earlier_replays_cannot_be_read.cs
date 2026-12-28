// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_every_reducer_partition_was_rebuilt_but_the_earlier_replays_cannot_be_read : given.a_replay_observer_job
{
    static readonly EventSequenceNumber _lastHandled = 42UL;

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reducer };
        _stateStorage.State.LastHandledEventSequenceNumber = _lastHandled;
        _stateStorage.State.HandledAllEvents = true;
        _stateStorage.State.Progress.TotalSteps = 2;
        _stateStorage.State.Progress.SuccessfulSteps = 2;
        GivenEarlierReplaysCannotBeRead();
    }

    async Task Because()
    {
        await _job.Start(_request);
        await _job.CompleteForTesting();
    }

    [Fact] void should_promote_the_rebuilt_read_model() => _replayServiceClient.Received(1).EndReplayFor(Arg.Is<ObserverDetails>(_ => _.Type == ObserverType.Reducer));
    [Fact] void should_let_the_observer_continue_after_the_last_replayed_event() => _observer.Received(1).ReplayedSuccessfullySince(
        _lastHandled, Arg.Any<IReadOnlyDictionary<Key, EventSequenceNumber>>(), Arg.Any<EventType[]>(), Arg.Any<DateTimeOffset>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
}
