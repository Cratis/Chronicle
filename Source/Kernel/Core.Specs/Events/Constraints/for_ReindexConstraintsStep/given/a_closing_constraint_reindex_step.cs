// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.InMemory.EventSequences;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.Extensions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.given;

public class a_closing_constraint_reindex_step : Specification
{
    protected readonly List<AppendedEvent> _events = [];
    protected readonly List<IConstraintDefinition> _definitions = [];
    protected ClosesStreamConstraintDefinition _closing;
    protected Storage.InMemory.Events.Constraints.ClosedStreamsConstraintStorage _rows;
    protected IClosedStreamsConstraintStorage _closures;
    protected IUniqueConstraintsStorage _uniqueStorage;
    protected ReindexConstraintsStepState _state;
    protected ReindexConstraintsStep _step;
    protected Catch<JobStepResult> _result;
    protected IEventSequence _sequence;
    protected IReservedEventSequenceIds _reservedIds;
    protected readonly JobId _jobId = JobId.New();
    protected ConstraintIndexRebuildRunId _runId = new(Guid.NewGuid());
    protected CancellationToken _cancellationToken;
    protected IStorage _storage;
    protected IEventTypesStorage _eventTypes;
    protected IEventSequenceStorage _eventsStorage;
    protected bool _ignoreEventTypeFilter;
    protected IJsonSchemaMetadataManager _metadata;
    protected IExpandoObjectConverter _converter;
    protected IEventTypeSchemaCache _schemaCache = new OwnGenerationSchemaCache();

    async Task Establish()
    {
        _closing = new("closing", ["Closed"], ClosedStreamDimensions.EventSourceId | ClosedStreamDimensions.EventStreamId, ["Reopened"], "period");
        _definitions.Add(_closing);
        _rows = new();
        _closures = Substitute.For<IClosedStreamsConstraintStorage>();
        _closures.GetForOwner(Arg.Any<ClosedStreamOwner>()).Returns(call => _rows.GetForOwner(call.Arg<ClosedStreamOwner>()));
        _closures.Reopen(Arg.Any<ClosedStreamOwner>(), Arg.Any<ClosedStreamScope>(), Arg.Any<CancellationToken>()).Returns(call => _rows.Reopen(call.Arg<ClosedStreamOwner>(), call.Arg<ClosedStreamScope>(), call.Arg<CancellationToken>()));
        _closures.Close(Arg.Any<ClosedStream>(), Arg.Any<CancellationToken>()).Returns(call => _rows.Close(call.Arg<ClosedStream>(), call.Arg<CancellationToken>()));

        _storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        _eventTypes = Substitute.For<IEventTypesStorage>();
        var sequence = Substitute.For<IEventSequenceStorage>();
        _eventsStorage = sequence;
        _storage.GetEventStore(Arg.Any<Concepts.EventStoreName>()).Returns(eventStore);
        eventStore.GetNamespace(Arg.Any<Concepts.EventStoreNamespaceName>()).Returns(@namespace);
        eventStore.Constraints.GetDefinitions().Returns(_ => _definitions.ToArray());
        eventStore.EventTypes.Returns(_eventTypes);
        @namespace.GetEventSequence(EventSequenceId.Log).Returns(sequence);
        @namespace.GetClosedStreamsConstraints(EventSequenceId.Log).Returns(_closures);
        _uniqueStorage = Substitute.For<IUniqueConstraintsStorage>();
        @namespace.GetUniqueConstraintsStorage(EventSequenceId.Log).Returns(_uniqueStorage);
        _eventTypes.GetFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>()).Returns(call =>
            new EventTypeSchema(new EventType(call.Arg<EventTypeId>(), EventTypeGeneration.First), EventTypeOwner.Server, EventTypeSource.Code, new JsonSchema()));
        sequence.GetFromSequenceNumber(EventSequenceNumber.First, eventTypes: Arg.Any<IEnumerable<EventType>>(), cancellationToken: Arg.Any<CancellationToken>()).Returns(call =>
        {
            var types = call.Arg<IEnumerable<EventType>>()?.Select(type => type.Id).ToArray();
            return new EventCursor(_events.Where(@event => _ignoreEventTypeFilter || types?.Contains(@event.Context.EventType.Id) != false).ToArray());
        });

        var silo = new TestKitSilo();
        _sequence = Substitute.For<IEventSequence>();
        _sequence.ConstraintIndexRebuildStarting(Arg.Any<ConstraintIndexRebuildRunId>(), Arg.Any<IEnumerable<ConstraintName>>()).Returns(call =>
        {
            _runId = call.Arg<ConstraintIndexRebuildRunId>();
            return Task.CompletedTask;
        });
        silo.AddProbe(_ => _sequence);
        silo.AddService(_storage);
        _metadata = Substitute.For<IJsonSchemaMetadataManager>();
        _converter = Substitute.For<IExpandoObjectConverter>();
        silo.AddService(_metadata);
        silo.AddService(_converter);
        silo.AddService(Substitute.For<IJobStepThrottle>());

        // Forwards so a specification can swap in the real cache after the grain is created.
        var schemaCache = Substitute.For<IEventTypeSchemaCache>();
        schemaCache.ReturnsForAll<ValueTask<JsonSchema>>(async call => await _schemaCache.GetProtectionSchemaFor(call.ArgAt<Concepts.EventStoreName>(0), call.ArgAt<EventTypeId>(1), call.ArgAt<EventTypeGeneration>(2), call.ArgAt<JsonSchema>(3)));
        silo.AddService(schemaCache);
        silo.AddService(NullLogger<ReindexConstraintsStep>.Instance);
        _reservedIds = Substitute.For<IReservedEventSequenceIds>();
        _reservedIds.WellKnownDestinationOf(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceId>()).Returns(Task.FromResult<EventSequenceId?>(null));
        silo.AddService(_reservedIds);
        silo.AddPersistentStateStorage<ReindexConstraintsStepState>(nameof(ReindexConstraintsStepState), Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps);
        _step = await silo.CreateGrainAsync<ReindexConstraintsStep>(_runId.Value, new JobStepKey(_jobId, "store", "ns"));
        _state = new() { EventSequenceId = EventSequenceId.Log, Changes = [new("closing", true, [ConstraintChangeType.EventAdded])] };
    }

    protected async Task Perform()
    {
        var run = _step.BeginTestRun();
        await using var registration = _cancellationToken.Register(run.Stop);
        _result = await run.Perform(_state);
    }

    protected static ExpandoObject Payload(string property, object value)
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)[property] = value;
        return content;
    }

    protected static AppendedEvent Event(EventTypeId type, ulong sequenceNumber, ExpandoObject? content = null) => new(
        EventContext.From("store", "ns", new EventType(type, EventTypeGeneration.First), EventSourceType.Default, "source", "transactions", "month", new EventSequenceNumber(sequenceNumber), CorrelationId.NotSet),
        content ?? new ExpandoObject());
}
