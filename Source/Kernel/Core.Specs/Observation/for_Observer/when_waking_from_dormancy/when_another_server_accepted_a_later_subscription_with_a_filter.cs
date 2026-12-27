// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The stamp of the record is not the one of the state: a later subscription was accepted than the one the record describes.
/// </summary>
public class when_another_server_accepted_a_later_subscription_with_a_filter : given.a_dormant_filtered_client_observer
{
    void Establish() => _stateStorage.State = _stateStorage.State with
    {
        DurableSubscription = _stateStorage.State.DurableSubscription! with { AlertLifecycleId = Guid.NewGuid() }
    };

    async Task Because() => await WakeAndSubscribeClientThatAcceptsB();

    [Fact] void should_not_resume_the_subscription() => _subscribedAfterWake.ShouldBeFalse();
    [Fact] void should_not_move_the_position() => _positionAfterWake.ShouldEqual(100UL);
    [Fact] void should_drop_the_record() => _recordedAfterWake.ShouldBeFalse();
    [Fact] void should_catch_the_later_client_up_from_where_the_observer_stood() => CatchUpFrom.ShouldEqual(100UL);
}
