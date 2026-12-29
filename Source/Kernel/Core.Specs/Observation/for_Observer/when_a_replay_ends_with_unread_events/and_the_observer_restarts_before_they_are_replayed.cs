// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_the_observer_restarts_before_they_are_replayed : given.an_observer_with_an_unfinished_replay
{
    async Task Because()
    {
        await ReportEndOfReplay();
        _continued.Clear();
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        await RunTimers();
    }

    [Fact] void should_replay_the_unread_events_of_each_partition() => _continued.Select(_ => (_.Request.Key, _.Request.FromSequenceNumber)).ShouldContainOnly((_partlyRead, (EventSequenceNumber)21UL), (_neverRead, EventSequenceNumber.First));
    [Fact] void should_not_start_the_whole_replay_again() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_afterReplay);
}
