// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_state_writes_are_suspended_by_a_live_delivery.given;

public class a_live_delivery_that_has_not_finished : for_Observer.given.an_observer_with_a_live_delivery_batch
{
    static readonly Key _deliveringPartition = "delivering";
    static readonly EventSequenceNumber _deliveringEvent = 41UL;
    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<ObserverSubscriberResult> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish() => _subscriber
        .OnNext(_deliveringPartition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
        .Returns(_ =>
        {
            _started.TrySetResult();
            return _result.Task;
        });

    protected async Task WhileDelivering(Func<Task> action)
    {
        var delivery = _observer.Handle(_deliveringPartition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _deliveringEvent)]);
        await _started.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        try
        {
            await action().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        }
        finally
        {
            _result.TrySetResult(ObserverSubscriberResult.Ok(_deliveringEvent));
            await delivery.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        }
    }
}
