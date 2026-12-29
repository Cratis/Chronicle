// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_verifying_live_start;

/// <summary>
/// The older batch was read against storage before the interruption, so it must not count as the verification that the
/// interruption asked for.
/// </summary>
public class and_the_hand_over_is_interrupted_while_an_older_batch_is_verified : given.a_queue_with_a_paused_gap_read
{
    async Task Because()
    {
        await _queue.Enqueue([MatchingAt(105)]);
        await _readStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await _queue.VerifyLiveDeliveryThrough(110UL);
        _resumeRead.TrySetResult();
        await _queue.AwaitQueueDepletion();

        _history = [MatchingAt(107)];
        _observer.GetState().Returns(new ObserverState { NextEventSequenceNumber = 106UL, RunningState = ObserverRunningState.Active });
        await Deliver(MatchingAt(110));
    }

    [Fact] void should_deliver_only_the_older_batch() => _handledEvents.ShouldEqual(1);
    [Fact] void should_request_catch_up() => _observer.Received(1).CatchUp();
}
