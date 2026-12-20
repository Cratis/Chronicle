// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

/// <summary>
/// A registration listing fewer types than the committed one, typically a client on the previous release reconnecting during a
/// rolling upgrade, does not narrow the subscription: the lifecycle widens within a lifetime (#6547), and narrowing takes a removal.
/// </summary>
public class with_a_narrowed_event_type_set : given.a_service_that_can_add
{
    async Task Establish()
    {
        var committed = new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition(
            "test-subscription-id", Source, [new EventType("kept-event-type", 1), new EventType("other-release-event-type", 1)]);
        _committed.Commit(committed);
        await Publish(committed);
    }

    async Task Because() => await _service.Add(Request(Source, new Contracts.Events.EventType { Id = "kept-event-type", Generation = 1 }));

    [Fact] void should_not_append_a_registration() => AppendedRegistrations().ShouldBeEmpty();

    [Fact] async Task should_keep_forwarding_the_types_the_other_release_handles() =>
        (await _committed.Store.Get("test-subscription-id"))!.EventTypes.Select(type => type.Id.Value).ShouldContainOnly("kept-event-type", "other-release-event-type");

    [Fact] void should_check_that_the_source_observer_is_established() => _observer.Received(1).IsSubscriptionEstablished();
}
