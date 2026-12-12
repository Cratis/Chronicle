// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Branches.for_ProductionCatchUp.given;

/// <summary>
/// An observer of the live rehearsal Staging, with production's observer of the same id that observes one event type.
/// </summary>
public class a_rehearsal_observer : Specification
{
    protected static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");
    protected static readonly ObserverKey _key = new("orders", "store", _scope.ScopedNamespace, EventSequenceId.Log);
    protected static readonly EventType _observed = new("order-placed", EventTypeGeneration.First);
    protected IGrainFactory _grainFactory;
    protected IStorage _storage;
    protected IObserver _production;
    protected IEventSequenceStorage _productionLog;
    protected ObserverState _productionState;
    protected EventSequenceNumber _nextObservedInProduction = EventSequenceNumber.Unavailable;
    protected List<Key> _failedInProduction = [];

    void Establish()
    {
        _grainFactory = Substitute.For<IGrainFactory>();
        _storage = Substitute.For<IStorage>();
        _production = Substitute.For<IObserver>();
        _productionLog = Substitute.For<IEventSequenceStorage>();
        _productionState = new ObserverState();
        _grainFactory.GetGrain<IObserver>(new ObserverKey("orders", "store", "tenant-a", EventSequenceId.Log)).Returns(_production);
        _production.GetState().Returns(_ => _productionState);
        _production.GetEventTypes().Returns(EventTypeSet.From([_observed]));
        _production.GetFailedPartitionKeys().Returns(_ => _failedInProduction);
        _storage.GetEventStore("store").GetNamespace("tenant-a").GetEventSequence(EventSequenceId.Log).Returns(_productionLog);
        _productionLog.GetNextSequenceNumberGreaterOrEqualThan(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>())
            .Returns(_ => _nextObservedInProduction);
    }

    protected static AppendedEvent EventAt(ulong sequenceNumber, Causation causation) => new(
        EventContext.From("store", _scope.ScopedNamespace, _observed, EventSourceType.Default, "order-1", EventStreamType.All, EventStreamId.Default, sequenceNumber, CorrelationId.New()) with
        {
            Causation = [causation]
        },
        new ExpandoObject());

    protected static Causation Watermark(ulong watermark) => BranchProvenance.ForWatermark(watermark, DateTimeOffset.UnixEpoch);

    protected static Causation Mirror(ulong originSequenceNumber) => BranchProvenance.ForMirror(originSequenceNumber, DateTimeOffset.UnixEpoch);
}
