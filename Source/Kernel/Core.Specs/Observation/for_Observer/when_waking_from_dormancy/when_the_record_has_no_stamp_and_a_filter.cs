// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The record was written by a server that does not stamp it, so nothing says its filter is still the one in force.
/// </summary>
public class when_the_record_has_no_stamp_and_a_filter : given.a_dormant_filtered_client_observer
{
    void Establish() => _stateStorage.State = _stateStorage.State with
    {
        DurableSubscription = _stateStorage.State.DurableSubscription! with { AlertLifecycleId = null }
    };

    async Task Because() => await WakeAndSubscribeClientThatAcceptsB();

    [Fact] void should_not_resume_the_subscription() => _subscribedAfterWake.ShouldBeFalse();
    [Fact] void should_not_move_the_position() => _positionAfterWake.ShouldEqual(100UL);
    [Fact] void should_drop_the_record() => _recordedAfterWake.ShouldBeFalse();
    [Fact] void should_catch_the_later_client_up_from_where_the_observer_stood() => CatchUpFrom.ShouldEqual(100UL);
}
