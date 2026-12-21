// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_a_blocked_observer;

public class and_the_lane_is_closed_without_reporting : given.a_blocked_observer_and_a_free_observer
{
    [Theory]
    [InlineData("unsubscribe")]
    [InlineData("spill all")]
    [InlineData("dispatch failure")]
    public async Task should_drop_the_suffix_without_sending_a_discard_notice(string close)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _blockedObserver.Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>()).Returns(async _ =>
        {
            started.TrySetResult();
            await _release.Task;
            if (close == "dispatch failure") throw new InvalidOperationException();
        });

        try
        {
            await _queue.Enqueue([EventFor("first"), EventFor("suffix")]);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            if (close == "unsubscribe") await _queue.Unsubscribe(_blockedObserverKey);
            if (close == "spill all") await _queue.SpillToCatchup();
        }
        finally
        {
            _release.TrySetResult();
        }

        await _queue.AwaitQueueDepletion();

        await _blockedObserver.DidNotReceive().Handle((Key)"suffix", Arg.Any<IEnumerable<AppendedEvent>>());
        await _blockedObserver.DidNotReceive().LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>());
    }

    void Destroy() => _queue.Dispose();
}
