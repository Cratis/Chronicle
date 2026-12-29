// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;

public class a_service_with_an_enforced_caller : a_service_that_can_add
{
    protected static readonly EventSequenceNumber _tail = 3;

    protected IKernelEventProof _proof;
    protected IEventSerializer _serializer;
    protected PrincipalKey _caller;
    protected AddEventStoreSubscriptions _request;

    protected virtual Authentication AuthenticationOptions => new() { EnforceStoreEntitlements = true };
    protected override IKernelEventProof? RegistrationProof => AuthenticationOptions.EnforceStoreEntitlements ? _proof : null;

    void Establish()
    {
        var options = Options.Create(new ChronicleOptions { Authentication = AuthenticationOptions, Observers = new() { SubscriptionReadyTimeout = 0 } });
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "caller", ClaimValueTypes.String, "https://authority.example")], "test"));
        _caller = PrincipalKey.From(principal, options.Value.Authentication);
        _proof = new KernelEventProof(new EphemeralDataProtectionProvider());
        _serializer = _committed.Serializer;
        _serializer.Serialize(Arg.Any<object>()).Returns(_ => new JsonObject());
        _committed.Commit(new("subscription"), new EventStoreSubscriptionRemoved(), _tail);

        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(_ => CommitLatestSignedRegistration());

        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
        _service = new(_grainFactory, _storage, options, _serializer, _eventTypes, accessor, _proof);

        _request = new AddEventStoreSubscriptions
        {
            TargetEventStore = Target,
            Subscriptions = [new() { Identifier = "subscription", SourceEventStore = Source, EventTypes = [] }]
        };
    }

    protected EventStoreSubscriptionAdded AppendedRegistration() =>
        _serializer.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<EventStoreSubscriptionAdded>().Last();

    protected AppendManyResult CommitLatestSignedRegistration() => new()
    {
        ConcurrencyCheckPerformed = true,
        SequenceNumbers = [_committed.Commit(new("subscription"), AppendedRegistration())]
    };

    protected void CommitSigned(EventSequenceNumber sequenceNumber, EventStoreSubscriptionAdded registration) =>
        _committed.Commit(new("subscription"), registration, sequenceNumber);

    protected EventStoreSubscriptionAdded SignedFor(EventSequenceNumber predecessor) =>
        EventStoreSubscriptionProvenance.Sign(
            _proof,
            Target,
            EventStoreNamespaceName.Default,
            "subscription",
            predecessor,
            new EventStoreSubscriptionAdded(Source, []) { Creator = _caller });
}
