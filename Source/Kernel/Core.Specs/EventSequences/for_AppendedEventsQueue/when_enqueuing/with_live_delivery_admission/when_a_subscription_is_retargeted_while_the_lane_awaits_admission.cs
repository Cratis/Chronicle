// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_live_delivery_admission;

/// <summary>
/// The observer re-subscribes while its delivery waits for a place. Spilling the stale subscription would leave the new
/// one live with a gap in front of it, so the spill must act on the lane's current subscription.
/// </summary>
public class when_a_subscription_is_retargeted_while_the_lane_awaits_admission : given.three_blocked_observers
{
    protected override ILiveDeliveryAdmission CreateAdmission() => new RetargetingAdmission(this);

    async Task Because()
    {
        await _queue.Enqueue([_event]);
        StartWorkers();
        await _queue.AwaitQueueDepletion();
    }

    [Fact] void should_move_every_observer_to_catch_up() => _observers.Sum(CatchUpCalls).ShouldEqual(ObserverCount);

    static int CatchUpCalls(IObserver observer) => observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.CatchUp));

    sealed class RetargetingAdmission(when_a_subscription_is_retargeted_while_the_lane_awaits_admission spec) : ILiveDeliveryAdmission
    {
        public int Limit => 1;

        public int InProgress => 0;

        public bool TryEnter()
        {
            foreach (var key in spec._keys)
            {
                spec._queue.Subscribe(key, [spec._eventType]).GetAwaiter().GetResult();
            }

            return false;
        }

        public Task WaitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Release()
        {
        }
    }
}
