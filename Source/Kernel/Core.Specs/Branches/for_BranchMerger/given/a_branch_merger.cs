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

    protected readonly ManualClock _clock = new();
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

    protected virtual BranchScope Scope => _scope;

    void Establish()
    {
        _grainFactory = Substitute.For<IGrainFactory>();
        _catalog = Substitute.For<IBranchCatalog>();
        _catalog.Find(Arg.Any<BranchScope>()).Returns(_ => _rehearsal);
        _catalog.BeginMerge(Scope).Returns(_fence);
        _grainFactory.GetGrain<IBranchCatalog>(Arg.Any<string>(), Arg.Any<string>()).Returns(_catalog);
        _storageCleanup = Substitute.For<IBranchStorageCleanup>();
        _grainFactory.GetGrain<IBranchStorageCleanup>(new BranchCatalogKey(EventStore, Scope.Namespace)).Returns(_storageCleanup);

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
        eventStore.GetNamespace(Scope.ScopedNamespace).Returns(_source);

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
        eventStore.GetNamespace(Scope.OriginNamespace).Returns(_origin);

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
            _clock);
    }

    protected IEventSequence CreateOriginSequence()
    {
        var sequence = Substitute.For<IEventSequence>();
        sequence.FenceForMerge(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<EventSourceId>>()).Returns(Array.Empty<EventSourceId>());
        sequence.When(EventBatchOn).Do(call =>
        {
            _appended.Add([.. call.ArgAt<IEnumerable<EventToAppend>>(1)]);
            _appendedScopes.Add(call.ArgAt<ConcurrencyScopes>(6));
        });
        sequence.AppendMergeBatch(default, default!, default!, default!, default!, default!, default!)
            .ReturnsForAnyArgs(call => new IdempotentAppendManyResult(AppendManyResult.Success(call.ArgAt<CorrelationId>(3), [])));
        return sequence;
    }

    protected static Task<IdempotentAppendManyResult> EventBatchOn(IEventSequence sequence) => BatchOn(sequence, true);

    protected static Task<IdempotentAppendManyResult> RenewalOn(IEventSequence sequence) => BatchOn(sequence, false);

    protected void TrackOriginLease(IEventSequence sequence, Action? afterEventBatch = null)
    {
        long renewedAt = 0;
        sequence.Configure().FenceForMerge(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<EventSourceId>>()).Returns(_ =>
        {
            renewedAt = _clock.GetTimestamp();
            return Array.Empty<EventSourceId>();
        });
        sequence.Configure().AppendMergeBatch(default, default!, default!, default!, default!, default!, default!).ReturnsForAnyArgs(call =>
        {
            var correlationId = call.ArgAt<CorrelationId>(3);
            if (_clock.GetElapsedTime(renewedAt) >= TimeSpan.FromMinutes(5))
            {
                return new IdempotentAppendManyResult(AppendManyResult.Failed(correlationId, [AppendError.MergeFenceLost]));
            }

            renewedAt = _clock.GetTimestamp();
            if (call.ArgAt<IEnumerable<EventToAppend>>(1).Any()) afterEventBatch?.Invoke();
            return new IdempotentAppendManyResult(AppendManyResult.Success(correlationId, []));
        });
    }

    protected IEventCursor OriginScanOf(params TimeSpan[] pages)
    {
        var completed = 0;
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns(Array.Empty<AppendedEvent>());
        cursor.MoveNext().Returns(_ =>
        {
            if (completed == pages.Length) return false;
            _clock.Advance(pages[completed++]);
            return true;
        });
        _originLog.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), (EventSourceId)"order-1").Returns(cursor);
        return cursor;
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
        _grainFactory.GetGrain<IEventSequence>(new EventSequenceKey(sequenceId, EventStore, Scope.OriginNamespace)).Returns(sequence);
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

    static Task<IdempotentAppendManyResult> BatchOn(IEventSequence sequence, bool hasEvents) =>
        sequence.AppendMergeBatch(
            Arg.Any<Guid>(),
            Arg.Is<IEnumerable<EventToAppend>>(events => events.Any() == hasEvents),
            Arg.Any<IReadOnlyList<IdempotencyKey?>>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<ConcurrencyScopes>());

    protected sealed class ManualClock : TimeProvider
    {
        long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _timestamp;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan elapsed) => _timestamp += elapsed.Ticks;
    }
}
