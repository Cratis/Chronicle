// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

using IObserver = Cratis.Chronicle.Observation.IObserver;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

/// <summary>
/// Production's event log, with the rehearsal Staging, the branch Late forked at 10 and the branch Early forked at 2
/// open. A projection, a reducer and a reactor observe the event type; the event at 5 is about to be changed.
/// </summary>
public class a_production_event_log_with_rehearsals_and_branches : an_event_sequence
{
    protected const ulong ChangedAt = 5UL;
    protected static readonly BranchDescriptor _rehearsal = BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch);
    protected static readonly BranchDescriptor _late = BranchDescriptor.ForBranch("Late", "late", BranchOrigin.Main, 10UL, [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(1)), DateTimeOffset.UnixEpoch);
    protected static readonly BranchDescriptor _early = BranchDescriptor.ForBranch("Early", "early", BranchOrigin.Main, 2UL, [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(1)), DateTimeOffset.UnixEpoch);
    protected readonly Dictionary<string, IObserver> _observers = [];
    protected IEventSequence _rehearsalLog;
    protected AppendedEvent _changedEvent;

    protected static EventStoreNamespaceName ScopedOf(BranchDescriptor branch) => BranchScope.For(EventStoreNamespace, branch).ScopedNamespace;

    protected IObserver ObserverIn(string observer, BranchDescriptor? branch) =>
        _observers[new ObserverKey(observer, EventStore, branch is null ? EventStoreNamespace : ScopedOf(branch), EventSequenceId.Log).ToString()];

    void Establish()
    {
        _changedEvent = new(
            EventContext.From(EventStore, EventStoreNamespace, _eventType, EventSourceType.Default, _eventSourceId, EventStreamType.All, EventStreamId.Default, ChangedAt, CorrelationId.New()),
            new ExpandoObject());
        _eventSequenceStorage.GetEventAt(ChangedAt).Returns(_changedEvent);
        _eventSequenceStorage.Redact(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<RedactionReason>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<IEnumerable<IdentityId>>(),
            Arg.Any<DateTimeOffset>()).Returns(_changedEvent);
        _eventSequenceStorage.Redact(
            _eventSourceId,
            Arg.Any<RedactionReason>(),
            Arg.Any<IEnumerable<EventType>>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<IEnumerable<IdentityId>>(),
            Arg.Any<DateTimeOffset>()).Returns([_eventType]);
        _namespaceStorage.Branches.GetOpen().Returns([_rehearsal, _late, _early]);

        var observers = Substitute.For<IObserverDefinitionsStorage>();
        observers.GetReplayableObserversForEventTypes(Arg.Any<IEnumerable<EventType>>()).Returns(
        [
            new ObserverDefinition("projection", [_eventType], EventSequenceId.Log, ObserverType.Projection, ObserverOwner.Client, true),
            new ObserverDefinition("reducer", [_eventType], EventSequenceId.Log, ObserverType.Reducer, ObserverOwner.Client, true),
            new ObserverDefinition("reactor", [_eventType], EventSequenceId.Log, ObserverType.Reactor, ObserverOwner.Client, true)
        ]);
        _eventStoreStorage.Observers.Returns(observers);

        foreach (var observer in new[] { "projection", "reducer", "reactor" })
        {
            foreach (var @namespace in new[] { EventStoreNamespace, ScopedOf(_rehearsal), ScopedOf(_late), ScopedOf(_early) })
            {
                _observers[new ObserverKey(observer, EventStore, @namespace, EventSequenceId.Log).ToString()] = Substitute.For<IObserver>();
            }
        }

        _silo.AddProbe<IObserver>(identity => _observers[identity.ToString()]);
        _rehearsalLog = Substitute.For<IEventSequence>();
        _silo.AddProbe<IEventSequence>(_ => _rehearsalLog);
    }
}
