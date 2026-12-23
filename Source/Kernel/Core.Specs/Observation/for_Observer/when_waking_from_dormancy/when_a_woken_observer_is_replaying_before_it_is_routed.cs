// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// A replay owns everything the routing was going to find, so the scheduled turn leaves the observer alone.
/// </summary>
public class when_a_woken_observer_is_replaying_before_it_is_routed : given.a_dormant_client_observer
{
    protected override int ResumeMaxEvents => 1;

    void Establish() => Append(EventAt(0), EventAt(1));

    async Task Because()
    {
        await Wake();
        _stateStorage.State = _stateStorage.State with { IsReplaying = true };
        await FinishWake();
    }

    [Fact] void should_not_ask_for_a_catch_up() => CatchUpsStarted.ShouldEqual(0);
    [Fact] void should_not_deliver_anything() => _delivered.Count.ShouldEqual(0);
}
