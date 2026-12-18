// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services.for_QueryExecutor;
using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_withdrawing;

[PerFactSpecificationLifecycle]
public class with_a_registration_revision : given.a_pinned_registration
{
    static readonly EventStoreSubscriptionId _id = new("subscription");
    EventToAppend[]? _withdrawal;
    bool _compareMatches = true;
    readonly Dictionary<JsonObject, object> _serialized = [];

    void Establish()
    {
        _manager.GetTouch(_id).Returns((Guid.NewGuid(), 0UL));
        _history.Serializer.Serialize(Arg.Any<object>()).Returns(call =>
        {
            var json = new JsonObject();
            _serialized.Add(json, call.Arg<object>());
            return json;
        });
        _manager.TryAppendWithdrawal(_id, Arg.Any<(EventSequenceNumber, Guid, ulong)>(), Arg.Any<EventToAppend[]>(), Arg.Any<Identity>())
            .Returns(call =>
            {
                if (!_compareMatches) return false;
                _withdrawal = call.Arg<EventToAppend[]>();
                foreach (var @event in _withdrawal)
                {
                    _history.Commit(_id, _serialized[@event.Content]);
                }
                return true;
            });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_commit_a_removal_and_restore_only_a_preceding_live_definition(bool hasPrecedingDefinition)
    {
        var previous = Existing(EventGenerationDelivery.Pinned, 2) with { NamedTags = [new(new("region"), "eu")] };
        if (hasPrecedingDefinition) Commit(previous);
        var revision = await Register();
        var result = await _service.Withdraw(Request(revision));

        result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Withdrawn);
        _withdrawal!.Length.ShouldEqual(hasPrecedingDefinition ? 2 : 1);
        _withdrawal[0].EventType.ShouldEqual(typeof(EventStoreSubscriptionRemoved).GetEventType());
        if (!hasPrecedingDefinition)
        {
            result.Current.ShouldBeNull();
            (await ReadCommitted()).Definition.ShouldBeNull();

            // An identical Add after the acknowledgement must append, not be a covered no-op.
            await _service.Add(_request);
            RegistrationEvents().ShouldEqual(2);
            (await ReadCommitted()).Definition!.EventTypes.Single().ShouldEqual(_pin);
            return;
        }

        var restored = (EventStoreSubscriptionAdded)_serialized[_withdrawal[1].Content];
        restored.EventTypes.Single().Generation.Value.ShouldEqual(2U);
        restored.GenerationDelivery.ShouldEqual(EventGenerationDelivery.Pinned);
        EventStoreSubscriptionCoverage.Matches((await ReadCommitted()).Definition, previous).ShouldBeTrue();
        restored.Creator.ShouldBeNull();
        restored.Proof.ShouldBeNull();
        result.Current!.LifetimeStart.ShouldEqual(result.Current.SequenceNumber);
        (await _service.Withdraw(Request(revision))).Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Changed);
    }

    [Fact]
    public async Task should_report_a_committed_withdrawal_when_the_revision_cannot_be_read_afterwards()
    {
        var revision = await Register();
        var touch = (Guid.Parse(revision.ManagerActivationId), revision.TouchCounter);
        _manager.GetTouch(_id).Returns(_ => _withdrawal is null ? touch : throw new InvalidOperationException("unavailable"));

        var result = await _service.Withdraw(Request(revision));

        result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Withdrawn);
        result.Current.ShouldBeNull();
        (await ReadCommitted()).Definition.ShouldBeNull();
    }

    [Theory]
    [InlineData("different-registration", EventStoreSubscriptionWithdrawalOutcome.Changed)]
    [InlineData("removed", EventStoreSubscriptionWithdrawalOutcome.Changed)]
    [InlineData("touched", EventStoreSubscriptionWithdrawalOutcome.Changed)]
    [InlineData("reactivated", EventStoreSubscriptionWithdrawalOutcome.Changed)]
    [InlineData("redacted-lifetime-start", EventStoreSubscriptionWithdrawalOutcome.Changed)]
    [InlineData("redacted-registration", EventStoreSubscriptionWithdrawalOutcome.NotActive)]
    public async Task should_refuse_without_writing_when_the_registration_is_no_longer_withdrawable(string change, EventStoreSubscriptionWithdrawalOutcome expected)
    {
        Commit(Existing(EventGenerationDelivery.Pinned, 2));
        var revision = await Register();
        _manager.ClearReceivedCalls();
        switch (change)
        {
            case "different-registration": Commit(Existing(EventGenerationDelivery.Pinned, 1)); break;
            case "removed": _history.Commit(_id, new EventStoreSubscriptionRemoved()); break;
            case "touched":
                _manager.TryTouch(_id, Arg.Any<EventSequenceNumber>()).Returns(_ =>
                {
                    _manager.GetTouch(_id).Returns((Guid.Parse(revision.ManagerActivationId), 1UL));
                    return true;
                });
                await _service.Add(_request);
                RegistrationEvents().ShouldEqual(1);
                break;
            case "reactivated": _manager.GetTouch(_id).Returns((Guid.NewGuid(), 0UL)); break;
            case "redacted-lifetime-start": _history.Redact(revision.LifetimeStart); break;
            case "redacted-registration": _history.Redact(revision.SequenceNumber); break;
        }

        var result = await _service.Withdraw(Request(revision));

        result.Outcome.ShouldEqual(expected);
        _withdrawal.ShouldBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_retry_or_reconcile_a_failed_compare(bool hadPreviousRegistration)
    {
        if (hadPreviousRegistration) Commit(Existing(EventGenerationDelivery.Pinned, 2));
        var revision = await Register();
        _manager.ClearReceivedCalls();
        _compareMatches = false;

        var result = await _service.Withdraw(Request(revision));

        result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Changed);
        _withdrawal.ShouldBeNull();
        await _manager.Received(1).TryAppendWithdrawal(
            _id, ((EventSequenceNumber)revision.SequenceNumber, Guid.Parse(revision.ManagerActivationId), revision.TouchCounter), Arg.Any<EventToAppend[]>(), Arg.Any<Identity>());
        await _manager.DidNotReceive().Remove(_id);
        await _manager.DidNotReceive().Add(Arg.Any<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>());
    }

    [Theory]
    [InlineData("append")]
    [InlineData("manage")]
    [InlineData("read-restored-source")]
    public async Task should_not_write_without_the_capabilities_needed_for_the_withdrawal(string missing)
    {
        Commit(Existing(EventGenerationDelivery.Pinned, 2) with { SourceEventStore = "old-source" });
        var revision = await Register();
        var denied = missing switch
        {
            "append" => WellKnownCapabilities.AppendEventStore,
            "manage" => WellKnownCapabilities.ManageEventStore,
            _ => WellKnownCapabilities.ReadEventStore
        };
        var decisions = Substitute.For<IAuthorizationDecisions>();
        decisions.Decide(Arg.Any<ClaimsPrincipal>(), Arg.Any<Capability>(), Arg.Any<AuthorizationScope>()).Returns(call =>
        {
            var scope = call.Arg<AuthorizationScope>();
            var capability = call.Arg<Capability>();
            return capability == denied && scope.EventStore?.Value == (missing == "read-restored-source" ? "old-source" : "target")
                ? AuthorizationDecision.Deny(AuthorizationReason.NotGranted, capability, scope)
                : AuthorizationDecision.Allow(AuthorizationReason.Granted, capability, scope);
        });
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(decisions)
            .AddSingleton(Options.Create(new ChronicleOptions { Authentication = new() { EnforceStoreEntitlements = true } }))
            .BuildServiceProvider();
        var context = new CallContext(new object(), new FakeServerCallContext(new DefaultHttpContext { RequestServices = services }));

        var error = await Catch.Exception(() => _service.Withdraw(Request(revision), context));

        error.ShouldBeOfExactType<RpcException>();
        ((RpcException)error).StatusCode.ShouldEqual(StatusCode.PermissionDenied);
        _withdrawal.ShouldBeNull();
    }

    Task<EventStoreSubscriptionHistory.Committed> ReadCommitted() => new EventStoreSubscriptionHistory(_storage.GetEventStore("target"), _history.Serializer, null).Read(_id);

    async Task<EventStoreSubscriptionRevision> Register() => (await _service.AddWithRevisions(_request)).Subscriptions.Single().Revision!;

    static WithdrawEventStoreSubscription Request(EventStoreSubscriptionRevision revision) =>
        new() { TargetEventStore = "target", Identifier = _id.Value, Revision = revision };
}
