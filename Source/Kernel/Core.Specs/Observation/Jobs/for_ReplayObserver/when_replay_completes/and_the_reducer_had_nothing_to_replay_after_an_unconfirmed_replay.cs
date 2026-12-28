// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

/// <summary>
/// The observer starts over from the first event, so nothing is left for a later replay to be held for.
/// </summary>
public class and_the_reducer_had_nothing_to_replay_after_an_unconfirmed_replay : given.a_reducer_replay_with_nothing_to_replay
{
    readonly List<JobId> _removedWhileReplaying = [];
    readonly List<JobId> _removed = [];
    JobState _unconfirmed;

    void Establish()
    {
        _unconfirmed = UnconfirmedReplay(3);
        GivenEarlierReplays(EarlierReplay(5, JobStatus.Failed, new TimeoutException()), _unconfirmed);
        _jobStorage.RemoveTerminal(Arg.Any<JobId>()).Returns(call =>
        {
            (_isReplaying ? _removedWhileReplaying : _removed).Add(call.Arg<JobId>());
            return Task.FromResult(Catch<bool>.Success(true));
        });
    }

    async Task Because()
    {
        await _job.Start(_request);
        await _job.CompletionNotification;
    }

    [Fact] async Task should_let_the_observer_continue_from_the_first_event() => await _observer.Received(1).Replayed(EventSequenceNumber.Unavailable, Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_forget_only_the_unconfirmed_replay() => _removed.ShouldContainOnly(_unconfirmed.Id);
    [Fact] void should_not_forget_it_before_the_observer_has_left_the_replay() => _removedWhileReplaying.ShouldBeEmpty();
}
