// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_reading_the_pending_key : Specification
{
    IEventSequenceStorage _events;
    FederationCertificateRegistry _registry;
    IEnumerable<EventType> _askedFor;

    void Establish()
    {
        _events = Substitute.For<IEventSequenceStorage>();
        _events.GetTailSequenceNumber(Arg.Do<IEnumerable<EventType>?>(_ => _askedFor = _), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamId?>(), Arg.Any<EventStreamType?>())
            .Returns(EventSequenceNumber.Unavailable);

        var eventStore = Substitute.For<IEventStoreStorage>();
        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        @namespace.GetEventSequence(EventSequenceId.Log).Returns(_events);
        eventStore.GetNamespace(EventStoreNamespaceName.Default).Returns(@namespace);
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore(EventStoreName.System).Returns(eventStore);

        _registry = new(storage, Substitute.For<IGrainFactory>(), Substitute.For<IEventSerializer>());
    }

    async Task Because() => await _registry.GetPendingKey();

    [Fact] void should_read_the_staged_key_events() => _askedFor.ShouldContain(typeof(FederationPendingKeyStaged).GetEventType());
    [Fact] void should_read_the_cleared_key_events() => _askedFor.ShouldContain(typeof(FederationPendingKeyCleared).GetEventType());
}
