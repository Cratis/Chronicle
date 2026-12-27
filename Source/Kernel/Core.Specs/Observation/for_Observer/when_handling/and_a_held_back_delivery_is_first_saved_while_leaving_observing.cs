// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// Leaving observing must not overwrite a held-back range first saved by a catch-up registration while the queue departure was pending.
/// </summary>
public class and_a_held_back_delivery_is_first_saved_while_leaving_observing : given.an_observer_with_subscription_for_specific_event_type
{
    readonly TaskCompletionSource _leaving = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _leave = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _floorIsReached;

    /// <inheritdoc/>
    protected override bool HeldBackFloorIsReached => _floorIsReached;

    async Task Establish()
    {
        await _observer.RegisterCatchingUpPartitions(["B"]);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        _appendedEventsQueues.Unsubscribe(Arg.Any<AppendedEventsQueueSubscription>()).Returns(_ =>
        {
            _leaving.SetResult();
            return _leave.Task;
        });
    }

    async Task Because()
    {
        var transition = _observer.TransitionTo<Disconnected>();
        try
        {
            await _leaving.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
            _floorIsReached = true;
            await _observer.RegisterCatchingUpPartitions(["C"]);
        }
        finally
        {
            _floorIsReached = false;
            _leave.SetResult();
        }

        await transition.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_keep_the_range_saved_while_the_transition_waited() =>
        (_stateStorage.State.HeldBackDeliveries?.Single()).ShouldEqual(new HeldBackPartition("B", 10UL, 10UL));
}
