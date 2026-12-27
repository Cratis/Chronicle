// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_reading_the_tail_times_out : given.a_new_client_observer
{
    static readonly TimeSpan _limit = TimeSpan.FromSeconds(1);
    static readonly TimeSpan _specTimeout = TimeSpan.FromSeconds(10);

    readonly DeliveryClock _clock = new();
    readonly TaskCompletionSource _timerArmed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<EventSequenceNumber> _tail = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _error;

    public and_reading_the_tail_times_out() => _timeProvider = _clock;

    void Establish()
    {
        _clock.TimerCreated = due =>
        {
            if (due == _limit) _timerArmed.TrySetResult();
        };
        _eventSequence.GetTailSequenceNumber().Returns(_tail.Task, Task.FromResult(EventSequenceNumber.Unavailable));
    }

    async Task Because()
    {
        var subscribing = Subscribe();
        _error = await Catch.Exception(async () =>
        {
            await _timerArmed.Task.WaitAsync(_specTimeout, TimeProvider.System);
            _clock.Advance(_limit);
            await subscribing.WaitAsync(_specTimeout, TimeProvider.System);
        });

        // Release the read after the bounded attempt. Even a real tail arriving this late must not be reported.
        _tail.TrySetResult(100UL);
        await subscribing.WaitAsync(_specTimeout, TimeProvider.System);
    }

    [Fact] void should_finish_subscribing_without_the_tail() => _error.ShouldBeNull();
    [Fact] async Task should_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeTrue();
    [Fact] void should_not_report_initial_positioning() => FirstPositions.ShouldBeEmpty();
    [Fact] void should_not_count_initial_positioning() => _measurements.SumOf(Counter).ShouldEqual(0);
    [Fact] void should_log_the_skipped_read_at_debug() =>
        _logs.StructuredDebug(nameof(ObserverLogMessages.InitialPositionTailReadSkipped)).Single()["ObserverId"].ShouldEqual(_observerId);
}
