// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// A client that filters nothing still sends a filter object; it cannot exclude an event, so the record is resumed from.
/// </summary>
public class when_the_record_has_no_stamp_and_no_filter : given.a_dormant_client_observer
{
    void Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            DurableSubscription = _stateStorage.State.DurableSubscription! with
            {
                AlertLifecycleId = null,
                Filters = new([], EventSourceType.Unspecified.Value, EventStreamType.All.Value)
            }
        };
        Append(EventAt(0));
    }

    async Task Because()
    {
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeTrue();
    [Fact] void should_deliver() => _delivered.Count.ShouldEqual(1);
}
