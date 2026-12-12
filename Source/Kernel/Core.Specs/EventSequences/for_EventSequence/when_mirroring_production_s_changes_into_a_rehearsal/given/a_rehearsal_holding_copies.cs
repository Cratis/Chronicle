// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

using IObserver = Cratis.Chronicle.Observation.IObserver;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_mirroring_production_s_changes_into_a_rehearsal.given;

/// <summary>
/// The rehearsal Staging appended its first event at 3, when production's tail was 2, and then copied production's
/// events 3 and 4 to 4 and 5. A projection observes the events.
/// </summary>
public class a_rehearsal_holding_copies : for_EventSequence.given.an_event_sequence_in_a_live_rehearsal
{
    protected IObserver _projection;
    protected readonly List<(EventSequenceNumber SequenceNumber, IEnumerable<Causation> Causation)> _redacted = [];
    protected readonly List<(EventSequenceNumber SequenceNumber, EventHash Hash, IEnumerable<Causation> Causation)> _revised = [];

    protected static readonly EventHash _originalHash = new("original");

    protected static AppendedEvent StoredAt(EventSequenceNumber sequenceNumber, IEnumerable<Causation>? causation = null)
    {
        var @event = EventAt(sequenceNumber, causation);
        return @event with { Context = @event.Context with { Hash = _originalHash } };
    }

    protected override void DescribeHistory()
    {
        _production.AddRange([StoredAt(0UL), StoredAt(1UL), StoredAt(2UL), StoredAt(3UL), StoredAt(4UL)]);
        _rehearsal.AddRange(
        [
            StoredAt(3UL, WatermarkedAt(2UL)),
            StoredAt(4UL, [BranchProvenance.ForMirror(3UL, DateTimeOffset.UnixEpoch)]),
            StoredAt(5UL, [BranchProvenance.ForMirror(4UL, DateTimeOffset.UnixEpoch)])
        ]);
    }

    protected void ProductionChanged(AppendedEvent changed)
    {
        var index = _production.FindIndex(_ => _.Context.SequenceNumber == changed.Context.SequenceNumber);
        _production[index] = changed;
    }

    void Establish()
    {
        _productionLog.GetEventAt(Arg.Any<EventSequenceNumber>()).Returns(call => _production.Single(_ => _.Context.SequenceNumber == call.Arg<EventSequenceNumber>()));
        _eventSequenceStorage.GetFromSequenceNumber(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSourceId?>(),
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamType?>(),
            Arg.Any<EventStreamId?>(),
            Arg.Any<IEnumerable<EventType>?>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IEventCursor>(new MaterializedEventCursor([.. _rehearsal.Where(_ => _.Context.SequenceNumber.Value >= call.ArgAt<EventSequenceNumber>(0).Value)])));
        _eventSequenceStorage.Redact(Arg.Any<EventSequenceNumber>(), Arg.Any<RedactionReason>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<IEnumerable<IdentityId>>(), Arg.Any<DateTimeOffset>())
            .Returns(call =>
            {
                _redacted.Add((call.ArgAt<EventSequenceNumber>(0), call.ArgAt<IEnumerable<Causation>>(3).ToArray()));
                return _rehearsal.Single(_ => _.Context.SequenceNumber == call.ArgAt<EventSequenceNumber>(0));
            });
        _eventSequenceStorage.Revise(Arg.Any<EventSequenceNumber>(), Arg.Any<EventType>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<IEnumerable<IdentityId>>(), Arg.Any<DateTimeOffset>(), Arg.Any<System.Dynamic.ExpandoObject>(), Arg.Any<EventHash>())
            .Returns(call =>
            {
                _revised.Add((call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventHash>(7), call.ArgAt<IEnumerable<Causation>>(3).ToArray()));
                return Task.CompletedTask;
            });

        var observers = Substitute.For<IObserverDefinitionsStorage>();
        observers.GetReplayableObserversForEventTypes(Arg.Any<IEnumerable<EventType>>()).Returns(
            [new ObserverDefinition("projection", [new EventType("some-event", EventTypeGeneration.First)], EventSequenceId.Log, ObserverType.Projection, ObserverOwner.Client, true)]);
        _eventStoreStorage.Observers.Returns(observers);
        _projection = Substitute.For<IObserver>();
        _silo.AddProbe<IObserver>(_ => _projection);
    }

    protected Task MirrorChanges() => _eventSequence.MirrorOriginChanges("source", [new EventType("some-event", EventTypeGeneration.First)]);
}
