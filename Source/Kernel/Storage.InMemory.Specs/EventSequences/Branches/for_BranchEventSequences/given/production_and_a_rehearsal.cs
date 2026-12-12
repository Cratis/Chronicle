// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Identities;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequences.given;

/// <summary>
/// Production's event log holds <c language="text">0: a</c>, <c language="text">1: b</c> and <c language="text">2: c</c>.
/// The event log of the rehearsal Staging is about to get its own events.
/// </summary>
public class production_and_a_rehearsal : Specification
{
    protected static readonly EventStoreNamespaceName _production = "tenant-a";
    protected static readonly BranchScope _rehearsal = BranchScope.ForRehearsal(_production, "Staging");
    protected static readonly EventType _placed = new("placed", EventTypeGeneration.First);
    protected EventSequenceStorage _productionLog;
    protected EventSequenceStorage _own;
    protected IEventStoreStorage _eventStore;
    protected IEventSequenceStorage _eventLog;

    async Task Establish()
    {
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _productionLog = new("store", _production, EventSequenceId.Log, identities);
        _own = new("store", _rehearsal.ScopedNamespace, EventSequenceId.Log, identities);
        _eventStore = Substitute.For<IEventStoreStorage>();
        _eventStore.GetNamespace(_production).GetEventSequence(EventSequenceId.Log).Returns(_productionLog);
        _eventLog = global::Cratis.Chronicle.Storage.EventSequences.Branches.BranchEventSequences.For(_rehearsal.ScopedNamespace, EventSequenceId.Log, _own, () => _eventStore);
        await _productionLog.AppendMany([Event(0, "a"), Event(1, "b"), Event(2, "c")]);
    }

    protected static async Task<IReadOnlyList<AppendedEvent>> ReadAll(IEventCursor cursor)
    {
        using (cursor)
        {
            var events = new List<AppendedEvent>();
            while (await cursor.MoveNext())
            {
                events.AddRange(cursor.Current);
            }

            return events;
        }
    }

    protected static string Describe(AppendedEvent @event) => $"{@event.Context.SequenceNumber.Value}: {@event.Context.EventSourceId.Value}";

    protected static EventToAppendToStorage Event(ulong sequenceNumber, string eventSourceId, params Concepts.Auditing.Causation[] causation) => new(
        sequenceNumber,
        EventSourceType.Default,
        eventSourceId,
        EventStreamType.All,
        EventStreamId.Default,
        _placed,
        CorrelationId.New(),
        causation,
        [],
        [],
        DateTimeOffset.UtcNow,
        new ExpandoObject(),
        EventHash.NotSet,
        new Subject(eventSourceId));
}
