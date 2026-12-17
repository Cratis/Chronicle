// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Branches.for_BranchMerger.given;

public class a_branch_merger : Specification
{
    protected const string EventStore = "store";
    protected static readonly DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    protected static readonly EventType _orderPlaced = new("order-placed", EventTypeGeneration.First);
    protected static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");

    protected readonly BranchMergeFence _fence = new(Guid.NewGuid(), []);
    protected BranchMerger _merger;
    protected IGrainFactory _grainFactory;
    protected IBranchCatalog _catalog;
    protected IEventSequence _originSequence;
    protected IBranchStorageCleanup _storageCleanup;
    protected IEventStoreNamespaceStorage _source;
    protected IEventStoreNamespaceStorage _origin;
    protected IEventSequenceStorage _sourceLog;
    protected IEventSequenceStorage _originLog;
    protected IEventTypesStorage _eventTypes;
    protected List<AppendedEvent> _rehearsalEvents = [];
    protected List<AppendedEvent> _originEvents = [];
    protected List<IEnumerable<EventToAppend>> _appended = [];
    protected List<ConcurrencyScopes> _appendedScopes = [];
    protected BranchDescriptor _rehearsal = BranchDescriptor.ForRehearsal("staging", true, _now);

    void Establish()
    {
        _grainFactory = Substitute.For<IGrainFactory>();
        _catalog = Substitute.For<IBranchCatalog>();
        _catalog.Find(Arg.Any<BranchScope>()).Returns(_ => _rehearsal);
        _catalog.BeginMerge(_scope).Returns(_fence);
        _grainFactory.GetGrain<IBranchCatalog>(Arg.Any<string>(), Arg.Any<string>()).Returns(_catalog);
        _storageCleanup = Substitute.For<IBranchStorageCleanup>();
        _grainFactory.GetGrain<IBranchStorageCleanup>(new BranchCatalogKey(EventStore, _scope.Namespace)).Returns(_storageCleanup);

        _originSequence = CreateOriginSequence();
        _grainFactory.GetGrain<IEventSequence>(Arg.Any<string>(), Arg.Any<string>()).Returns(_originSequence);

        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStore);
        _eventTypes = Substitute.For<IEventTypesStorage>();
        _eventTypes.GetFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>()).Returns(new EventTypeSchema(_orderPlaced, EventTypeOwner.Client, EventTypeSource.Code, new JsonSchema()));
        eventStore.EventTypes.Returns(_eventTypes);
        eventStore.ReadModels.GetAll().Returns([]);

        _source = Substitute.For<IEventStoreNamespaceStorage>();
        _source.GetEventSequences().Returns([EventSequenceId.Log, EventSequenceId.System]);
        _sourceLog = Substitute.For<IEventSequenceStorage>();
        _sourceLog.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>()).Returns(_ => CursorOver(_rehearsalEvents));
        _source.GetEventSequence(EventSequenceId.Log).Returns(_sourceLog);
        eventStore.GetNamespace(_scope.ScopedNamespace).Returns(_source);

        _origin = Substitute.For<IEventStoreNamespaceStorage>();
        _originLog = Substitute.For<IEventSequenceStorage>();
        _originLog.GetFromSequenceNumber(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSourceId?>(),
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamType?>(),
            Arg.Any<EventStreamId?>(),
            Arg.Any<IEnumerable<EventType>?>()).Returns(call =>
            {
                var from = call.ArgAt<EventSequenceNumber>(0);
                var eventSourceId = call.ArgAt<EventSourceId?>(1);
                return CursorOver([.. _originEvents.Where(_ => _.Context.SequenceNumber.Value >= from.Value && (eventSourceId is null || _.Context.EventSourceId == eventSourceId))]);
            });
        _origin.GetEventSequence(EventSequenceId.Log).Returns(_originLog);
        eventStore.GetNamespace(_scope.Namespace).Returns(_origin);

        var schemaCache = Substitute.For<IEventTypeSchemaCache>();
        schemaCache.ReturnsForAll<ValueTask<JsonSchema>>(call => ValueTask.FromResult(call.ArgAt<JsonSchema>(3)));
        var converter = new ExpandoObjectConverter(new TypeFormats());

        _merger = new BranchMerger(
            _grainFactory,
            storage,
            Substitute.For<IJsonSchemaMetadataManager>(),
            converter,
            schemaCache,
            NullLogger<BranchMerger>.Instance,
            new FixedClock());
    }

    protected IEventSequence CreateOriginSequence()
    {
        var sequence = Substitute.For<IEventSequence>();
        sequence.FenceForMerge(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<EventSourceId>>()).Returns(Array.Empty<EventSourceId>());
        sequence.AppendMergeBatch(
            Arg.Any<Guid>(),
            Arg.Do<IEnumerable<EventToAppend>>(_ => _appended.Add([.. _])),
            Arg.Any<IReadOnlyList<IdempotencyKey?>>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Do<ConcurrencyScopes>(_appendedScopes.Add))
            .Returns(new IdempotentAppendManyResult(AppendManyResult.Success(CorrelationId.New(), [])));
        return sequence;
    }

    protected (IEventSequence Sequence, IEventSequenceStorage Storage) AddSecondOriginSequence(EventSourceId eventSourceId)
    {
        EventSequenceId sequenceId = "orders";
        _source.GetEventSequences().Returns([EventSequenceId.Log, sequenceId, EventSequenceId.System]);
        var source = Substitute.For<IEventSequenceStorage>();
        source.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>()).Returns(_ => CursorOver([EventFor(eventSourceId, 0, Watermark(4))]));
        _source.GetEventSequence(sequenceId).Returns(source);

        var origin = Substitute.For<IEventSequenceStorage>();
        origin.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), eventSourceId).Returns(_ => CursorOver([]));
        _origin.GetEventSequence(sequenceId).Returns(origin);
        var sequence = CreateOriginSequence();
        _grainFactory.GetGrain<IEventSequence>(new EventSequenceKey(sequenceId, EventStore, _scope.OriginNamespace)).Returns(sequence);
        return (sequence, origin);
    }

    protected static AppendedEvent EventFor(EventSourceId eventSourceId, ulong sequenceNumber, params Causation[] causation) => new(
        EventContext.From(EventStore, "tenant-a", _orderPlaced, EventSourceType.Default, eventSourceId, EventStreamType.All, EventStreamId.Default, sequenceNumber, CorrelationId.New()) with
        {
            Causation = causation
        },
        new ExpandoObject());

    protected static Causation Watermark(ulong originTail) => BranchProvenance.ForWatermark(originTail, _now);

    protected static IEventCursor CursorOver(IEnumerable<AppendedEvent> events)
    {
        var cursor = Substitute.For<IEventCursor>();
        var batch = events.ToArray();
        cursor.MoveNext().Returns(batch.Length > 0, false);
        cursor.Current.Returns(batch);
        return cursor;
    }

    sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => _now;
    }
}
