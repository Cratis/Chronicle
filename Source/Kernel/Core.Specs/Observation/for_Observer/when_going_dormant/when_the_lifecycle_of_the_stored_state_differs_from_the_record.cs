// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_going_dormant;

public class when_the_lifecycle_of_the_stored_state_differs_from_the_record : given.a_subscribed_client_observer
{
    async Task Because()
    {
        await RunWatchdogAfter(TimeSpan.Zero);
        _stateStorage.State = _stateStorage.State with { AlertLifecycleId = Guid.NewGuid() };
        await RunWatchdogAfter(_dormantPeriod);
    }

    [Fact] void should_record_the_subscription_again_before_releasing() => Recorded!.AlertLifecycleId.ShouldEqual(_stateStorage.State.AlertLifecycleId);
    [Fact] void should_release() => ReleaseRequests.ShouldEqual(1);
}
