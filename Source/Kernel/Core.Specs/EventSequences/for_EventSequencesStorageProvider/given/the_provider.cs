// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.given;

public class the_provider : Specification
{
    protected EventSequencesStorageProvider provider = null!;
    protected IStorage storage = null!;
    protected INamespaceIncarnations namespaceIncarnations = null!;
    protected IReservedEventSequenceIds reservedEventSequenceIds = null!;
    protected IEventStoreStorage eventStoreStorage = null!;
    protected IEventStoreNamespaceStorage eventStoreNamespaceStorage = null!;
    protected IEventTypesStorage eventTypesStorage = null!;
    protected IEventSequenceStorage eventSequenceStorage = null!;
    protected ILogger<EventSequencesStorageProvider> logger = null!;

    void Establish()
    {
        storage = Substitute.For<IStorage>();
        reservedEventSequenceIds = Substitute.For<IReservedEventSequenceIds>();
        eventStoreStorage = Substitute.For<IEventStoreStorage>();
        eventStoreNamespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        eventTypesStorage = Substitute.For<IEventTypesStorage>();
        eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        logger = Substitute.For<ILogger<EventSequencesStorageProvider>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        namespaceIncarnations = Substitute.For<INamespaceIncarnations>();
        provider = new(storage, reservedEventSequenceIds, namespaceIncarnations, logger);

        storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(eventStoreNamespaceStorage);
        eventStoreStorage.EventTypes.Returns(eventTypesStorage);
        eventStoreNamespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(eventSequenceStorage);

        eventTypesStorage.GetLatestForAllEventTypes().Returns(Task.FromResult<IEnumerable<EventTypeSchema>>([]));
        eventSequenceStorage.GetTailSequenceNumbersForEventTypes(Arg.Any<IEnumerable<EventType>>())
            .Returns(Task.FromResult<IImmutableDictionary<EventType, EventSequenceNumber>>(ImmutableDictionary<EventType, EventSequenceNumber>.Empty));
    }
}
