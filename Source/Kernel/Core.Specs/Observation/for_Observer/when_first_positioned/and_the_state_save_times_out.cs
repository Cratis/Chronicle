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
    readonly TaskCompletionSource _timerArmed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    TimeSpan _bound;
    Exception? _error;

    public and_the_state_save_times_out() => _timeProvider = _clock;

    void Establish()
    {
        var messaging = new SiloMessagingOptions();
        _bound = messaging.ResponseTimeout > messaging.SystemResponseTimeout ? messaging.ResponseTimeout : messaging.SystemResponseTimeout;
        _clock.TimerCreated = due =>
        {
            if (due == _bound) _timerArmed.TrySetResult();
        };
        _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));
        _snapshots.BeforeWrite = () => _release.Task;
    }

    async Task Because()
    {
        var subscribing = Subscribe();
        await _timerArmed.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _clock.Advance(_bound + TimeSpan.FromSeconds(1));
        _error = await Catch.Exception(() => subscribing.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
    }

    // The save stays unconfirmed until every fact has run.
    void Destroy() => _release.TrySetResult();

    [Fact] void should_report_that_the_save_outcome_is_unknown() => _error.ShouldBeOfExactType<ObserverStateSaveOutcomeUnknown>();
    [Fact] void should_not_report_initial_positioning() => FirstPositions.ShouldBeEmpty();
    [Fact] void should_not_count_initial_positioning() => _measurements.SumOf(Counter).ShouldEqual(0);
}
