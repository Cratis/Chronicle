// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Sequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using EventType = Cratis.Chronicle.Concepts.Events.EventType;
using StoredContext = Cratis.Chronicle.Concepts.Events.EventContext;
using StoredEvent = Cratis.Chronicle.Concepts.Events.AppendedEvent;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;

internal class ClientReleaseFixture(JsonSchema schema)
{
    internal static readonly EventType Type = new("registered", 1);
    readonly SubjectProtection _protection = new();
    readonly ExpandoObjectConverter _converter = new(new TypeFormats());

    internal EventCompliance Compliance => new(_protection.Manager, _converter, new OwnGenerationSchemaCache());
    internal EventTypeSchema Registration => new(Type, EventTypeOwner.Client, EventTypeSource.Code, schema);

    internal async Task<StoredEvent> Store(JsonObject content, string subject, ulong sequenceNumber, bool erased)
    {
        var encrypted = await _protection.Manager.Apply("store", "tenant", schema, subject, content);
        if (erased) await _protection.Erase("store", "tenant", subject);
        var context = StoredContext.Empty with
        {
            EventStore = "store",
            Namespace = "tenant",
            EventSourceId = subject,
            Subject = subject,
            EventType = Type,
            SequenceNumber = sequenceNumber
        };
        return new(context, _converter.ToExpandoObject(encrypted, schema));
    }

    internal Task<IEnumerable<Sequences.AppendedEvent>> ReadForClient(JsonSerializerOptions options, params StoredEvent[] events)
    {
        var storage = Substitute.For<IStorage>();
        var store = Substitute.For<IEventStoreStorage>();
        var ns = Substitute.For<IEventStoreNamespaceStorage>();
        var sequence = Substitute.For<IEventSequenceStorage>();
        var cursor = Substitute.For<IEventCursor>();
        storage.GetEventStore("store").Returns(store);
        store.GetNamespace("tenant").Returns(ns);
        ns.GetEventSequence("log").Returns(sequence);
        store.EventTypes.GetDefinition(Type.Id).Returns(new EventTypeDefinition(Type.Id, EventTypeOwner.Client, false, [new(Type.Generation, schema)], []));
        store.EventTypes.GetFor(Arg.Any<IEnumerable<EventType>>()).Returns([Registration]);
        sequence.GetFromSequenceNumberWithHistory(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<EventStreamId?>(), Arg.Any<IEnumerable<EventType>>()).Returns(cursor);
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns(events);
        return Sequences.AppendedEvent.FromSequenceNumber(storage, Compliance, options, Substitute.For<ILargeReadWarnings>(), "store", "tenant", "log", 1);
    }
}
