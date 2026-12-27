// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.given;

public class a_backfill : Specification
{
    protected static readonly EventTypeId TypeId = "backfilled-type";
    protected IStorage _storage;
    protected IEventStoreNamespaceStorage _namespaceStorage;
    protected EventStoreNamespaceName _namespace = EventStoreNamespaceName.Default;
    protected IEnumerable<EventSequenceId> _listedSequences = [];
    protected IEventSequenceStorage _sequence;
    protected IEventTypesStorage _eventTypes;
    protected StoredEventGenerations _snapshot;
    protected EventTypeDefinition _definition;
    protected List<GenerationToAdd> _additions = [];
    protected List<StoredEventGenerations> _writes = [];
    protected Func<StoredEventGenerations, bool> _writeResult = _ => true;
    protected Func<bool, Task> _recordScanClosed = _ => Task.CompletedTask;
    protected List<string> _calls = [];
    protected JobStepResult _result;
    protected CapturingLogger<EventTypeGenerationBackfill> _logger = new();
    protected IStorageErrorClassifier _storageErrors = Substitute.For<IStorageErrorClassifier>();
    protected CancellationToken _cancellationToken;
    protected EventSequenceNumber[] _eventNumbers = [0];
    protected Func<Exception?> _migrationFailure = () => null;
    EventTypeGenerationBackfill _backfill;

    protected IList<string> ErrorMessages => _result is not null && _result.TryGetError(out var error) ? error.ErrorMessages : [];

    void Establish()
    {
        var first = JsonSchema.FromJson("""{"type":"object","properties":{"value":{"type":"string"},"details":{"type":"string"}}}""");
        var second = JsonSchema.FromJson("""{"type":"object","properties":{"value":{"type":"string"}}}""");
        var third = JsonSchema.FromJson("""{"type":"object","properties":{"renamed":{"type":"string"}}}""");
        _definition = new(TypeId, EventTypeOwner.Server, false, [new(1, first), new(2, second), new(3, third)], [new(1, 2, [], new JsonObject(), new JsonObject()), new(2, 3, [], new JsonObject { ["renamed"] = "value" }, new JsonObject { ["value"] = "renamed" })]);
        _snapshot = new(0, TypeId, "source", Subject.NotSet, 1, new Dictionary<EventTypeGeneration, string> { [1] = """{"value":"original","details":"keep me"}""", [2] = """{"value":"derived"}""" }, 0, "observed");
        _storage = Substitute.For<IStorage>();
        _eventTypes = Substitute.For<IEventTypesStorage>();
        var store = _storage.GetEventStore((EventStoreName)"store");
        store.EventTypes.Returns(_eventTypes);
        _eventTypes.GetDefinition(TypeId).Returns(_ => _definition);
        _namespaceStorage = store.GetNamespace(_namespace);
        _namespaceStorage.GetEventSequences().Returns(_ => Task.FromResult(_listedSequences));
        _sequence = RegisterSequence(EventSequenceId.Log);
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var actualMigrations = new EventTypeMigrations(_storage, converter);
        var migrations = Substitute.For<IEventTypeMigrations>();
        migrations.MigrateToAllGenerations(Arg.Any<EventTypeDefinition>(), Arg.Any<EventType>(), Arg.Any<JsonObject>(), Arg.Any<ExpandoObject>())
            .Returns(call => _migrationFailure() is { } error
                ? Task.FromException<IDictionary<EventTypeGeneration, ExpandoObject>>(error)
                : actualMigrations.MigrateToAllGenerations(call.Arg<EventTypeDefinition>(), call.Arg<EventType>(), call.Arg<JsonObject>(), call.Arg<ExpandoObject>()));
        _backfill = new(_storage, migrations, Substitute.For<IJsonSchemaMetadataManager>(), converter, new EventHashCalculator(), closed =>
        {
            _calls.Add($"scan:{closed}");
            return _recordScanClosed(closed);
        });
    }

    protected IEventSequenceStorage RegisterSequence(EventSequenceId id, IEventStoreNamespaceStorage? namespaceStorage = null)
    {
        var sequence = Substitute.For<IEventSequenceStorage>();
        (namespaceStorage ?? _namespaceStorage).GetEventSequence(id).Returns(sequence);
        sequence.GetStoredGenerations(Arg.Any<EventSequenceNumber>())
            .Returns(call => _snapshot with { SequenceNumber = call.Arg<EventSequenceNumber>() });
        sequence.TryAddGenerations(Arg.Any<StoredEventGenerations>(), Arg.Any<IEnumerable<GenerationToAdd>>()).Returns(call =>
        {
            var observed = call.Arg<StoredEventGenerations>();
            _writes.Add(observed);
            _additions.AddRange(call.Arg<IEnumerable<GenerationToAdd>>());
            return _writeResult(observed);
        });
        sequence.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<EventStreamId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>()).Returns(_ => CreateCursor());
        return sequence;
    }

    protected async Task Perform()
    {
        _eventTypes.When(types => types.GetDefinition(TypeId)).Do(_ => _calls.Add("definition"));
        _result = await _backfill.Perform("store", _namespace, TypeId, _logger, _cancellationToken);
    }

    protected string AddedValue() => (string)((IDictionary<string, object?>)_additions[0].Content)["renamed"]!;

    protected Task VerifyScansFromTheBeginning(int count, IEventSequenceStorage? sequence = null) =>
        (sequence ?? _sequence).Received(count).GetFromSequenceNumber(EventSequenceNumber.First, eventTypes: Arg.Any<IEnumerable<EventType>?>());

    IEventCursor CreateCursor()
    {
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns(_eventNumbers.Select(number => new AppendedEvent(EventContext.From("store", _namespace, new(TypeId, 2), EventSourceType.Default, "source", EventStreamType.All, EventStreamId.Default, number, CorrelationId.NotSet), new ExpandoObject())).ToArray());
        return cursor;
    }
}
