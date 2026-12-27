// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_the_reducer_had_nothing_to_replay : given.a_reducer_replay_with_nothing_to_replay
{
    async Task Because()
    {
        await _job.Start(_request);
        await _job.CompletionNotification;
    }

    [Fact] void should_not_begin_or_end_a_replay_on_the_silos() => _replayServiceClient.ReceivedCalls().ShouldBeEmpty();
    [Fact] async Task should_let_the_observer_continue_from_the_first_event() => await _observer.Received(1).Replayed(EventSequenceNumber.Unavailable, Arg.Any<ulong?>(), Arg.Any<JobId>());
}
