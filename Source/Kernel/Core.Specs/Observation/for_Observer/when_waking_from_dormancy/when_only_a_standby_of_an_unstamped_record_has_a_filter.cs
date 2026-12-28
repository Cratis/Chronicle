// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_only_a_standby_of_an_unstamped_record_has_a_filter : given.a_dormant_client_observer_with_a_standby
{
    void Establish()
    {
        var record = _stateStorage.State.DurableSubscription!;
        _stateStorage.State = _stateStorage.State with
        {
            DurableSubscription = record with
            {
                AlertLifecycleId = null,
                Standbys = [record.Standbys![0] with { Filters = new(["a"], EventSourceType.Unspecified.Value, EventStreamType.All.Value) }]
            }
        };
        Append(EventAt(0));
    }

    async Task Because()
    {
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_not_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_not_move_the_position() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(0UL);
    [Fact] void should_drop_the_record_and_its_standbys() => _stateStorage.State.DurableSubscription.ShouldBeNull();
}
