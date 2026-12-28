// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_they_can_not_be_stored_at_first : given.an_observer_with_an_unfinished_replay
{
    ObserverState _before;
    ObserverState _afterFailure;
    Exception? _failure;

    async Task Because()
    {
        _before = await _observer.GetState();
        _faultable.FailNextWrite(new IOException("The state could not be stored"));
        _failure = await FailToReportEndOfReplay();
        _afterFailure = await _observer.GetState();
        _writes.Clear();
        await EndReplayAndContinue();
    }

    [Fact] void should_tell_the_job() => _failure.ShouldBeOfExactType<IOException>();
    [Fact] void should_leave_the_cursor_until_they_are_stored() => _afterFailure.NextEventSequenceNumber.ShouldEqual(_before.NextEventSequenceNumber);
    [Fact] void should_not_remember_the_unstored_conclusion() => _afterFailure.LastConcludedReplayJob.ShouldBeNull();
    [Fact] void should_still_be_replaying_until_they_are_stored() => _afterFailure.RunningState.ShouldEqual(ObserverRunningState.Replaying);
    [Fact] void should_store_the_cursor_together_with_the_partitions() => _writes.First(_ => _.Next == _afterReplay).Replaying.ShouldContainOnly(_partlyRead, _neverRead);
    [Fact] void should_replay_the_unread_events() => _continued.Select(_ => _.Request.FromSequenceNumber).ShouldContainOnly((EventSequenceNumber)21UL, EventSequenceNumber.First);
}
