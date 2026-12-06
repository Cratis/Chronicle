// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using ContractEventStoreSubscriptionDefinition = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;

public class a_service_with_an_enforced_caller : a_service_that_can_add
{
    protected static readonly EventSequenceNumber _tail = 3;

    protected readonly List<AppendedEvent> _log = [];
    protected readonly Dictionary<ulong, object> _contents = [];
    protected IKernelEventProof _proof;
    protected IEventSerializer _serializer;
    protected PrincipalKey _caller;
    protected AddEventStoreSubscriptions _request;

    protected virtual Authentication AuthenticationOptions => new() { EnforceStoreEntitlements = true };

    void Establish()
    {
        var options = Options.Create(new ChronicleOptions { Authentication = AuthenticationOptions });
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "caller", ClaimValueTypes.String, "https://authority.example")], "test"));
        _caller = PrincipalKey.From(principal, options.Value.Authentication);
        _proof = new KernelEventProof(new EphemeralDataProtectionProvider());
        _serializer = Substitute.For<IEventSerializer>();
        _serializer.Serialize(Arg.Any<object>()).Returns(new JsonObject());
        _serializer.Deserialize(Arg.Any<AppendedEvent>()).Returns(call => _contents.TryGetValue(((AppendedEvent)call[0]).Context.SequenceNumber.Value, out var content) ? content : new object());
        _log.Add(Committed(_tail, typeof(EventStoreSubscriptionRemoved).GetEventType()));

        var storageSequence = Substitute.For<IEventSequenceStorage>();
        storageSequence.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>()).Returns(_ => Task.FromResult<EventSequenceNumber>(_log.Max(entry => entry.Context.SequenceNumber)!));
        storageSequence
            .GetWindow(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<EventStreamId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(CursorBefore((EventSequenceNumber)call[1])));
        var eventStore = Substitute.For<IEventStoreStorage>();
        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStore);
        eventStore.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(@namespace);
        @namespace.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(storageSequence);

        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Concepts.Auditing.Causation>>(), Arg.Any<Concepts.Identities.Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(new AppendManyResult { ConcurrencyCheckPerformed = true });

        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
        _service = new(_grainFactory, _storage, options, accessor, _proof, _serializer);

        _request = new AddEventStoreSubscriptions
        {
            TargetEventStore = "target-event-store",
            Subscriptions = [new ContractEventStoreSubscriptionDefinition { Identifier = "subscription", SourceEventStore = "source-event-store", EventTypes = [] }]
        };
    }

    protected Guid ReservationToken() =>
        (Guid)_subscriptionsManager.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(IEventStoreSubscriptionsManager.Reserve)).GetArguments()[1]!;

    protected EventStoreSubscriptionAdded AppendedRegistration() =>
        (EventStoreSubscriptionAdded)_serializer.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(IEventSerializer.Serialize)).GetArguments()[0]!;

    protected static AppendedEvent Committed(EventSequenceNumber sequenceNumber, EventType type) =>
        new(EventContext.Empty with { SequenceNumber = sequenceNumber, EventType = type, EventSourceId = "subscription" }, new ExpandoObject());

    protected void CommitSigned(EventSequenceNumber sequenceNumber, EventStoreSubscriptionAdded registration)
    {
        _log.Add(Committed(sequenceNumber, typeof(EventStoreSubscriptionAdded).GetEventType()));
        _contents[sequenceNumber.Value] = registration;
    }

    protected EventStoreSubscriptionAdded SignedFor(EventSequenceNumber predecessor) =>
        EventStoreSubscriptionProvenance.Sign(
            _proof,
            "target-event-store",
            EventStoreNamespaceName.Default,
            "subscription",
            predecessor,
            new EventStoreSubscriptionAdded("source-event-store", []) { Creator = _caller });

    IEventCursor CursorBefore(EventSequenceNumber until)
    {
        var cursor = Substitute.For<IEventCursor>();
        var found = _log.Where(_ => _.Context.SequenceNumber <= until).OrderByDescending(_ => _.Context.SequenceNumber).Take(1).ToArray();
        var more = found.Length > 0;
        cursor.MoveNext().Returns(_ =>
        {
            var current = more;
            more = false;
            return Task.FromResult(current);
        });
        cursor.Current.Returns(found);
        return cursor;
    }
}
