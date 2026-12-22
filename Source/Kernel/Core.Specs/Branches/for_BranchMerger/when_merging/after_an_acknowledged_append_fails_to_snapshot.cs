// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class after_an_acknowledged_append_fails_to_snapshot : an_event_sequence_in_a_branch
{
    readonly List<AppendedEvent> _events = [];
    readonly List<EventToAppend> _copied = [];
    SnapshottingSequenceStorage _snapshots;
    BranchMerger _merger;
    AppendResult _append;
    int _merged;
    bool _snapshotFailed;

    protected override async Task<EventSequence> CreateEventSequence()
    {
        _silo = new();
        ConfigureSilo();
        _snapshots = new(_ => Task.CompletedTask)
        {
            BeforeWrite = () =>
            {
                if (_events.Count == 0) return Task.CompletedTask;
                _snapshotFailed = true;
                return Task.FromException(new SimulatedStateWriteError());
            }
        };
        _silo.Options.StorageFactory = _ => _snapshots;
        _stateStorage = _snapshots;
        return await base.CreateEventSequence();
    }

    protected override void OnEventStored(AppendedEvent appendedEvent) => _events.Add(appendedEvent);

    void Establish()
    {
        // Model a catalog activation that lost all its confirmed ids. Only durable state rows are discoverable.
        var newCatalog = Substitute.For<IBranchCatalog>();
        newCatalog.BeginMerge(_scope).Returns(new BranchMergeFence(Guid.NewGuid(), []));
        newCatalog.Find(_scope).Returns(_branch);
        _namespaceStorage.GetEventSequences().Returns(_ => _snapshots.RecordExists ? [SequenceId] : []);
        _eventSequenceStorage.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>())
            .Returns(call => CursorOver(_events.Where(e => e.Context.SequenceNumber >= call.Arg<EventSequenceNumber>())));

        var factory = Substitute.For<IGrainFactory>();
        factory.GetGrain<IBranchCatalog>(new BranchCatalogKey(EventStore, _scope.Namespace)).Returns(newCatalog);
        factory.GetGrain<IBranchStorageCleanup>(new BranchCatalogKey(EventStore, _scope.Namespace)).Returns(Substitute.For<IBranchStorageCleanup>());
        var branchSequence = Substitute.For<IEventSequence>();
        branchSequence.DrainAppends().Returns(_ => _eventSequence.DrainAppends());
        factory.GetEventSequence(SequenceId, EventStore, Namespace).Returns(branchSequence);

        var origin = Substitute.For<IEventStoreNamespaceStorage>();
        var originStorage = Substitute.For<IEventSequenceStorage>();
        originStorage.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId>())
            .Returns(_ => CursorOver([]));
        origin.GetEventSequence(SequenceId).Returns(originStorage);
        _eventStoreStorage.GetNamespace(_scope.OriginNamespace).Returns(origin);

        var originSequence = Substitute.For<IEventSequence>();
        factory.GetEventSequence(SequenceId, EventStore, _scope.OriginNamespace).Returns(originSequence);
        originSequence.FenceForMerge(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<EventSourceId>>()).Returns(Array.Empty<EventSourceId>());
        originSequence.AppendMergeBatch(
                Arg.Any<Guid>(),
                Arg.Do<IEnumerable<EventToAppend>>(_copied.AddRange),
                Arg.Any<IReadOnlyList<IdempotencyKey?>>(),
                Arg.Any<CorrelationId>(),
                Arg.Any<IEnumerable<Causation>>(),
                Arg.Any<Identity>(),
                Arg.Any<ConcurrencyScopes>())
            .Returns(new IdempotentAppendManyResult(AppendManyResult.Success(CorrelationId.New(), [])));

        _expandoObjectConverter.ToJsonObject(Arg.Any<System.Dynamic.ExpandoObject>(), Arg.Any<JsonSchema>()).Returns(new System.Text.Json.Nodes.JsonObject());
        _merger = new(factory, _storage, _complianceManager, _expandoObjectConverter, _schemaCache, NullLogger<BranchMerger>.Instance);
    }

    async Task Because()
    {
        _append = await AppendAnEvent();
        _merged = await _merger.Merge(EventStore, _scope, []);
    }

    static IEventCursor CursorOver(IEnumerable<AppendedEvent> events)
    {
        var cursor = Substitute.For<IEventCursor>();
        var batch = events.ToArray();
        cursor.MoveNext().Returns(batch.Length > 0, false);
        cursor.Current.Returns(batch);
        return cursor;
    }

    [Fact] void should_acknowledge_the_append() => _append.IsSuccess.ShouldBeTrue();
    [Fact] void should_have_failed_the_snapshot() => _snapshotFailed.ShouldBeTrue();
    [Fact] void should_merge_the_acknowledged_event() => _merged.ShouldEqual(1);
    [Fact] void should_copy_the_acknowledged_source() => _copied.Single().EventSourceId.ShouldEqual(_eventSourceId);
}
