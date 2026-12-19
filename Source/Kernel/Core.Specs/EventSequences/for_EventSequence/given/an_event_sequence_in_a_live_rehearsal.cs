// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

/// <summary>
/// The event log of a live rehearsal, with production's event log and the rehearsal's own event log kept in lists.
/// </summary>
public class an_event_sequence_in_a_live_rehearsal : an_event_sequence
{
    protected static readonly BranchScope _scope = BranchScope.ForRehearsal(EventStoreNamespace, "Staging");
    protected readonly List<AppendedEvent> _production = [];
    protected readonly List<AppendedEvent> _rehearsal = [];
    protected readonly List<EventToAppendToStorage> _copies = [];
    protected IEventSequenceStorage _productionLog;
    protected bool _rehearsalIsOpen = true;

    protected override EventStoreNamespaceName Namespace => _scope.ScopedNamespace;

    protected static IEnumerable<Causation> WatermarkedAt(EventSequenceNumber watermark) => [BranchProvenance.ForWatermark(watermark, DateTimeOffset.UnixEpoch)];

    protected static IEnumerable<Causation> MergedFromTheRehearsal() => [BranchProvenance.ForMerge(_scope, EventSequenceId.Log, 0UL, DateTimeOffset.UnixEpoch)];

    protected static AppendedEvent EventAt(EventSequenceNumber sequenceNumber, IEnumerable<Causation>? causation = null) => new(
        EventContext.From(EventStore, EventStoreNamespace, new EventType("some-event", EventTypeGeneration.First), EventSourceType.Default, "source", EventStreamType.All, EventStreamId.Default, sequenceNumber, CorrelationId.New()) with
        {
            Causation = causation ?? []
        },
        new ExpandoObject());

    /// <summary>
    /// Describe what production and the rehearsal hold before the event log activates.
    /// </summary>
    protected virtual void DescribeHistory()
    {
    }

    protected override void ConfigureSequenceName()
    {
        DescribeHistory();
        var rehearsal = BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch);
        var catalog = Substitute.For<IBranchCatalog>();
        catalog.EnsureWritable(Arg.Any<BranchScope>(), Arg.Any<EventSequenceId>()).Returns(rehearsal);
        _silo.AddProbe(_ => catalog);

        var productionNamespace = Substitute.For<IEventStoreNamespaceStorage>();
        productionNamespace.Branches.GetOpen().Returns(_ => _rehearsalIsOpen ? [rehearsal] : []);
        _productionLog = Substitute.For<IEventSequenceStorage>();
        _eventStoreStorage.GetNamespace(EventStoreNamespace).Returns(productionNamespace);
        productionNamespace.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_productionLog);
        _productionLog.GetTailSequenceNumber().Returns(_ => _production.Count == 0 ? EventSequenceNumber.Unavailable : _production[^1].Context.SequenceNumber);
        _productionLog.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var start = call.ArgAt<EventSequenceNumber>(0).Value;
                var end = call.ArgAt<EventSequenceNumber>(1).Value;
                return Task.FromResult<IEventCursor>(new MaterializedEventCursor([.. _production.Where(_ => _.Context.SequenceNumber.Value >= start && _.Context.SequenceNumber.Value <= end)]));
            });

        _eventSequenceStorage.GetTailSequenceNumber().Returns(_ => _rehearsal.Count == 0 ? EventSequenceNumber.Unavailable : _rehearsal[^1].Context.SequenceNumber);
        _eventSequenceStorage.GetEventAt(Arg.Any<EventSequenceNumber>()).Returns(call => _rehearsal.Single(_ => _.Context.SequenceNumber == call.Arg<EventSequenceNumber>()));
        _eventSequenceStorage.AppendMany(Arg.Any<IEnumerable<EventToAppendToStorage>>())
            .Returns(call =>
            {
                var batch = call.Arg<IEnumerable<EventToAppendToStorage>>().ToArray();
                _copies.AddRange(batch);
                var appended = batch.Select(_ => EventAt(_.SequenceNumber, _.Causation)).ToArray();
                _rehearsal.AddRange(appended);
                return Task.FromResult(Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>.Success(appended));
            });

        _stateStorage.State.SequenceNumber = _rehearsal.Count == 0 ? EventSequenceNumber.First : _rehearsal[^1].Context.SequenceNumber.Next();
    }

    protected override void OnEventStored(AppendedEvent appendedEvent) =>
        _rehearsal.Add(EventAt(appendedEvent.Context.SequenceNumber, _appendedCausation));
}
