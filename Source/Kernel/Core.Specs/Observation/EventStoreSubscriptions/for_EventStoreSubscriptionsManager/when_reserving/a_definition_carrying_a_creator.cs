// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_reserving;

public class a_definition_carrying_a_creator : given.a_manager_reading_durable_records
{
    IEnumerable<EventStoreSubscriptionDefinition> _result;

    async Task Establish() => await CreateManager();

    async Task Because()
    {
        await _manager.Reserve(Definition() with { Creator = new EventStoreSubscriptionCreator("issuer", "subject", false) }, Guid.NewGuid());
        _result = await _manager.GetSubscriptionDefinitions();
    }

    [Fact] void should_apply_the_definition() => _result.Count().ShouldEqual(1);
    [Fact] void should_not_record_the_creator() => _result.Single().Creator.ShouldBeNull();
}
