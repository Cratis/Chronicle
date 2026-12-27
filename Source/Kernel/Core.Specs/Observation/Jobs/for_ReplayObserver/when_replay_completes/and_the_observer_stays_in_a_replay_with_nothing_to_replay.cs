// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

/// <summary>
/// The observer answers without leaving the replay when it no longer runs this job.
/// </summary>
public class and_the_observer_stays_in_a_replay_with_nothing_to_replay : given.a_reducer_replay_with_nothing_to_replay
{
    void Establish()
    {
        GivenEarlierReplays(UnconfirmedReplay(3));
        _observer.Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>()).Returns(Task.CompletedTask);
    }

    async Task Because()
    {
        await _job.Start(_request);
        await _job.CompletionNotification;
    }

    [Fact] async Task should_report_the_replay_once() => await _observer.Received(1).Replayed(EventSequenceNumber.Unavailable, Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] async Task should_keep_the_unconfirmed_replay_for_the_next_replay_to_see() => await _jobStorage.DidNotReceive().RemoveTerminal(Arg.Any<JobId>());
}
