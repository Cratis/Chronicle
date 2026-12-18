// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_releasing_a_reservation;

public class after_a_registration_was_committed : given.a_manager_reading_durable_records
{
    Guid _token;
    bool _released;
    IEnumerable<EventStoreSubscriptionDefinition> _result;

    async Task Establish()
    {
        await CreateManager();
        _token = Guid.NewGuid();
        await _manager.Reserve(Definition(), _token);
        await _manager.Add(Definition());
    }

    async Task Because()
    {
        _released = await _manager.ReleaseReservation(SubscriptionName, _token);
        _result = await _manager.GetSubscriptionDefinitions();
    }

    [Fact] void should_not_release_it() => _released.ShouldBeFalse();
    [Fact] void should_keep_the_committed_subscription() => _result.Count().ShouldEqual(1);
}
