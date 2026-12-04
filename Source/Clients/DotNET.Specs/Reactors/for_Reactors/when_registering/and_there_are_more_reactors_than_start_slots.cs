// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.for_Reactors.when_registering;

public class and_there_are_more_reactors_than_start_slots : given.a_paced_reactor_registry
{
    int _subscriptionsBeforeSettle;
    bool _registerWaitedForQueuedStarts;
    bool _secondRegisterWaitedForTheSameStarts;

    void Establish()
    {
        for (var reactor = 0; reactor < 4; reactor++)
        {
            _reactors.Add($"paced-{reactor}", builder => builder.On<Started>(_ => { }));
        }
    }

    async Task Because()
    {
        await _reactors.Discover();
        var registration = _reactors.Register();
        _subscriptionsBeforeSettle = ReactorSubscriptions;
        _registerWaitedForQueuedStarts = !registration.IsCompleted;
        _secondRegisterWaitedForTheSameStarts = ReferenceEquals(registration, _reactors.Register());
        _clock.Advance(SettleTime);
        await registration.WaitAsync(Deadline, TimeProvider.System);
    }

    [Fact] void should_open_two_streams_first() => _subscriptionsBeforeSettle.ShouldEqual(2);

    [Fact] void should_not_treat_the_queued_starts_as_registered()
    {
        _registerWaitedForQueuedStarts.ShouldBeTrue();
        _secondRegisterWaitedForTheSameStarts.ShouldBeTrue();
    }

    [Fact] void should_complete_register_after_all_streams_open() => ReactorSubscriptions.ShouldEqual(4);
}
