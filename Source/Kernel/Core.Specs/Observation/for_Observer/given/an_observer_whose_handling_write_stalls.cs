// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.given;
using Cratis.Chronicle.Storage.Observation;
using Orleans.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_whose_handling_write_stalls : an_observer_with_subscription_for_specific_event_type
{
    protected readonly blockable_observer_state_write _stateWrite = new();
    protected readonly DeliveryClock _clock = new();

    public an_observer_whose_handling_write_stalls()
    {
        _timeProvider = _clock;
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _stateWrite : null!;
    }

    protected static TimeSpan BeyondTheStateWriteBound
    {
        get
        {
            var messaging = new SiloMessagingOptions();
            var bound = messaging.ResponseTimeout > messaging.SystemResponseTimeout ? messaging.ResponseTimeout : messaging.SystemResponseTimeout;
            return bound + TimeSpan.FromSeconds(1);
        }
    }

    protected int DeactivationRequests => _silo.GrainRuntime.Mock.Invocations.Count(invocation => invocation.Method.Name == nameof(IGrainRuntime.DeactivateOnIdle));

    protected bool MarkerHeld { get; private set; }

    protected async Task<Exception?> HandleWhileTheWriteStalls()
    {
        var wait = TimeSpan.FromSeconds(10);
        var beyondBound = BeyondTheStateWriteBound;
        var timerArmed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _clock.TimerCreated = dueTime =>
        {
            if (dueTime + TimeSpan.FromSeconds(1) == beyondBound) timerArmed.TrySetResult();
        };

        var handling = _observer.Handle("Something", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);
        await _stateWrite.Writing.Task.WaitAsync(wait, TimeProvider.System);
        MarkerHeld = _stateWrite.State.InFlightPartitions.Contains("Something");

        // Storage signals entry before the caller arms the timeout.
        await timerArmed.Task.WaitAsync(wait, TimeProvider.System);
        _clock.Advance(beyondBound);
        return await Cratis.Specifications.Catch.Exception(() => handling.WaitAsync(wait, TimeProvider.System));
    }
}
