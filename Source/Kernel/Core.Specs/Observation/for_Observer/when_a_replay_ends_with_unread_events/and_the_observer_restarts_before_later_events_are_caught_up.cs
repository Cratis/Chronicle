// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

/// <summary>
/// A catch-up of the whole observer left the partition out and moved the cursor to 60, past the partition's event 45.
/// </summary>
public class and_the_observer_restarts_before_later_events_are_caught_up : given.an_observer_with_an_unfinished_replay
{
    static readonly EventSequenceNumber _later = 45UL;
    bool _sequenceIsAvailable;
    Key[] _heldForReplay;
    Exception? _interruption;

    async Task Establish()
    {
        OnlyUnreadPartition(20UL);
        await EndReplayAndContinue();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 60UL };
        _eventSequence.Configure().GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(call =>
            {
                if (!_sequenceIsAvailable) throw new InvalidOperationException("the silo stopped");
                return call.ArgAt<EventSequenceNumber>(0) <= _later ? _later : EventSequenceNumber.Unavailable;
            });
    }

    async Task Because()
    {
        _interruption = await Cratis.Specifications.Catch.Exception(() => LastContinuedReplayEnds(_replayEnd, handledAllEvents: true));
        _heldForReplay = [.. _faultable.Persisted!.ReplayingPartitions];
        _sequenceIsAvailable = true;
        await Crash();
        _jobsManager.ClearReceivedCalls();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        await RunTimers();
    }

    [Fact] void should_have_interrupted_the_catch_up() => _interruption.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_have_ended_the_replay_of_the_partition() => _heldForReplay.ShouldBeEmpty();
    [Fact] void should_catch_up_from_the_first_event_after_the_replay() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>().Select(_ => (_.Key, _.FromSequenceNumber)).ShouldContainOnly((_partlyRead, _afterReplay));
}
