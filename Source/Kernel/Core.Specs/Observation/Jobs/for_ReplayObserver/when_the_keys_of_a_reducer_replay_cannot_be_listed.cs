// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

/// <summary>
/// A listing that failed is not an empty one: the job fails before it completes, and the observer is not released.
/// </summary>
public class when_the_keys_of_a_reducer_replay_cannot_be_listed : given.a_reducer_replay_with_nothing_to_replay
{
    void Establish()
    {
        GivenEarlierReplays(UnconfirmedReplay(3));
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(_ => throw new TimeoutException());
    }

    async Task Because()
    {
        await _job.Start(_request);
        await _job.CompletionNotification;
    }

    [Fact] async Task should_not_report_the_replay_as_completed() => await _observer.DidNotReceive().Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] async Task should_not_release_the_observer() => await _observer.DidNotReceive().ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] async Task should_keep_the_unconfirmed_replay_for_the_next_replay_to_see() => await _jobStorage.DidNotReceive().RemoveTerminal(Arg.Any<JobId>());
}
