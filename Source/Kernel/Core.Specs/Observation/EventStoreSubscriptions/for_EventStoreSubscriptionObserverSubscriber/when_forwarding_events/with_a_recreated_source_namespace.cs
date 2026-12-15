// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_recreated_source_namespace : given.a_subscriber_with_events
{
    INamespaceMarkerStorage _marker = null!;
    IdempotencyKey[] _keys = null!;

    void Establish()
    {
        var source = Substitute.For<IEventStoreStorage, IHaveNamespaceIncarnations>();
        _marker = Substitute.For<INamespaceMarkerStorage>();
        ((IHaveNamespaceIncarnations)source).GetNamespaceMarker(Arg.Any<EventStoreNamespaceName>()).Returns(_marker);
        _storage.GetEventStore(new EventStoreName("Admin")).Returns(source);
        _marker.Get().Returns(new NamespaceMarker(Guid.NewGuid(), true, 1));
    }

    async Task Because()
    {
        await Forward();
        _marker.Get().Returns(new NamespaceMarker(Guid.NewGuid(), true, 2));
        await Forward();
        _keys = ForwardingKeys().ToArray();
    }

    [Fact] void should_use_distinct_keys_for_the_same_sequence_numbers_in_the_new_incarnation() => _keys.Distinct().Count().ShouldEqual(_events.Length * 2);
}
