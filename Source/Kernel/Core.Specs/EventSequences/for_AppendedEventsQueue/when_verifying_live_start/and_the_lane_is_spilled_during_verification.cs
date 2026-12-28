// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_verifying_live_start;

public class and_the_lane_is_spilled_during_verification : given.a_queue_with_a_paused_gap_read
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_report_the_in_flight_batch_once_without_delivering_it(bool pauseStateRead)
    {
        var state = new TaskCompletionSource<ObserverState>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (pauseStateRead)
        {
            _observer.GetState().Returns(_ =>
            {
                _readStarted.TrySetResult();
                return state.Task;
            });
        }

        try
        {
            await _queue.Enqueue([Doorbell()]);
            await _readStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            await _queue.SpillMatchingToCatchup([MatchingAt(106)]);
        }
        finally
        {
            state.TrySetResult(new ObserverState { NextEventSequenceNumber = 105UL, RunningState = ObserverRunningState.Active });
            _resumeRead.TrySetResult();
        }

        await _queue.AwaitQueueDepletion();

        await _observer.Received(1).LiveDeliveriesDiscarded(Arg.Is<IReadOnlyList<DiscardedLiveDelivery>>(ranges =>
            ranges.SequenceEqual(new[] { new DiscardedLiveDelivery("partition", 105UL, 105UL) })));
        _handledEvents.ShouldEqual(0);
    }
}
