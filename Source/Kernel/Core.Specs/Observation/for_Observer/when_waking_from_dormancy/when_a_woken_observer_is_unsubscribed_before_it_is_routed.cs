// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_a_woken_observer_is_unsubscribed_before_it_is_routed : given.a_dormant_client_observer
{
    protected override int ResumeMaxEvents => 1;

    void Establish() => Append(EventAt(0), EventAt(1));

    async Task Because()
    {
        await Wake();
        await _observer.Unsubscribe();
        await FinishWake();
    }

    [Fact] void should_not_ask_for_a_catch_up() => CatchUpsStarted.ShouldEqual(0);
    [Fact] async Task should_not_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
