// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_releasing_a_reservation;

public class that_is_still_pending : given.a_manager_reading_durable_records
{
    Guid _token;
    bool _released;
    IEnumerable<EventStoreSubscriptionDefinition> _result;

    async Task Establish()
    {
        await CreateManager();
        _token = Guid.NewGuid();
        await _manager.Reserve(Definition(), _token);
    }

    async Task Because()
    {
        _released = await _manager.ReleaseReservation(SubscriptionName, _token);
        _result = await _manager.GetSubscriptionDefinitions();
    }

    [Fact] void should_report_it_was_released() => _released.ShouldBeTrue();
    [Fact] void should_remove_the_subscription_that_did_not_exist_before() => _result.ShouldBeEmpty();
}
