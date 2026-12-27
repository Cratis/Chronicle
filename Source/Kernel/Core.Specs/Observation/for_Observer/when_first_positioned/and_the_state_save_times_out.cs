// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.given;
using Cratis.Chronicle.Storage.Observation;
using Orleans.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_the_state_save_times_out : given.a_new_client_observer
{
    readonly DeliveryClock _clock = new();

    public and_the_state_save_times_out() => _timeProvider = _clock;

    [Fact]
    async Task should_not_report_a_position_from_an_unconfirmed_save()
    {
        var messaging = new SiloMessagingOptions();
        var bound = messaging.ResponseTimeout > messaging.SystemResponseTimeout ? messaging.ResponseTimeout : messaging.SystemResponseTimeout;
        var timerArmed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _clock.TimerCreated = due =>
        {
            if (due == bound) timerArmed.TrySetResult();
        };
        _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));
        _snapshots.BeforeWrite = () => release.Task;

        try
        {
            var subscribing = Subscribe();
            await timerArmed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            _clock.Advance(bound + TimeSpan.FromSeconds(1));

            var error = await Catch.Exception(() => subscribing.WaitAsync(TimeSpan.FromSeconds(10)));
            error.ShouldBeOfExactType<ObserverStateSaveOutcomeUnknown>();
            FirstPositions.ShouldBeEmpty();
            _measurements.SumOf(Counter).ShouldEqual(0);
        }
        finally
        {
            release.TrySetResult();
        }
    }
}
