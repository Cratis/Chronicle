// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor.given;

public class a_reactor_with_a_signed_event : Specification
{
    protected static readonly EventSequenceNumber _slot = 7;
    protected static readonly EventSequenceNumber _predecessorSlot = 3;
    protected static readonly PrincipalKey _holder = new("issuer", "subject");

    protected IKernelEventProof _proof;
    protected IEventStoreSubscriptionsManager _manager;
    protected IEventSequenceStorage _sequence;
    protected EventStoreSubscriptionsReactor _reactor;
    protected EventStoreSubscriptionAdded _signed;
    protected EventContext _context;
    protected EventSequenceNumber _storedPredecessor = _predecessorSlot;
    protected bool _predecessorRedacted;
    protected virtual bool EnforceStoreEntitlements => true;

    void Establish()
    {
        _proof = new KernelEventProof(new EphemeralDataProtectionProvider());
        _manager = Substitute.For<IEventStoreSubscriptionsManager>();
        _sequence = Substitute.For<IEventSequenceStorage>();
        _sequence
            .GetWindow(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<EventStreamId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(_ => ReadPredecessor());

        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStore);
        eventStore.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(@namespace);
        @namespace.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_sequence);

        var factory = Substitute.For<IGrainFactory>();
        factory.GetGrain<IEventStoreSubscriptionsManager>("target", null).Returns(_manager);
        var options = Options.Create(new ChronicleOptions { Authentication = new() { EnforceStoreEntitlements = EnforceStoreEntitlements } });
        _reactor = new(factory, storage, Substitute.For<ILogger<EventStoreSubscriptionsReactor>>(), options, _proof);

        var unsigned = new EventStoreSubscriptionAdded("source", [new EventType("customer", 1)]) { Creator = _holder };
        _signed = EventStoreSubscriptionProvenance.Sign(_proof, "target", "default", "subscription", _predecessorSlot, unsigned);
        _context = ContextFor("target", "default");
    }

    protected static EventContext ContextFor(EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        EventContext.Empty with
        {
            EventStore = eventStore,
            Namespace = @namespace,
            EventType = typeof(EventStoreSubscriptionAdded).GetEventType(),
            EventSourceId = "subscription",
            SequenceNumber = _slot
        };

    protected EventStoreSubscriptionCreator? CreatorRecorded() =>
        _manager.ReceivedCalls().Select(call => (EventStoreSubscriptionDefinition)call.GetArguments()[0]!).Single().Creator;

    protected virtual Task<IEventCursor> ReadPredecessor() => Task.FromResult(CursorAt(_storedPredecessor, _predecessorRedacted));

    static IEventCursor CursorAt(EventSequenceNumber predecessor, bool redacted)
    {
        var cursor = Substitute.For<IEventCursor>();
        var more = true;
        cursor.MoveNext().Returns(_ =>
        {
            var current = more;
            more = false;
            return Task.FromResult(current);
        });
        var found = redacted
            ? new AppendedEvent(EventContext.Empty with { SequenceNumber = predecessor, EventType = new(GlobalEventTypes.Redaction, EventTypeGeneration.First) }, new ExpandoObject())
            : AppendedEvent.EmptyWithEventSequenceNumber(predecessor);
        cursor.Current.Returns([found]);
        return cursor;
    }
}
