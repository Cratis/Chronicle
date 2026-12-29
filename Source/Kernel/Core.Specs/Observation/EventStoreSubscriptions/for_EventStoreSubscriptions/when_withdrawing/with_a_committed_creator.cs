// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services.for_QueryExecutor;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_withdrawing;

[PerFactSpecificationLifecycle]
public class with_a_committed_creator : given.a_pinned_registration
{
    const string CreatorIssuer = "https://authority.example";
    const string CreatorSubject = "creator";
    static readonly EventStoreSubscriptionId _id = new("subscription");
    readonly Guid _activation = Guid.NewGuid();
    readonly IKernelEventProof _proof = new KernelEventProof(new EphemeralDataProtectionProvider());

    [Fact]
    public async Task should_withdraw_the_creators_registration()
    {
        await using var services = Services(canManage: true);
        var request = Commit(withCreator: true);

        var result = await _service.Withdraw(request, Context(services, CreatorIssuer));

        result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Withdrawn);
        result.Current.ShouldBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_withhold_the_revision_from_another_principal(bool includeRevision)
    {
        await using var services = Services(canManage: true);
        var request = Commit(withCreator: true);
        if (!includeRevision) request.Revision = null;

        var result = await _service.Withdraw(request, Context(services, "https://other-authority.example"));

        result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Changed);
        result.Current.ShouldBeNull();
        await _manager.DidNotReceive().TryAppendWithdrawal(_id, Arg.Any<(EventSequenceNumber, Guid, ulong)>(), Arg.Any<EventToAppend[]>(), Arg.Any<Identity>());
    }

    [Fact]
    public async Task should_not_accept_a_creator_without_a_matching_proof()
    {
        await using var services = Services(canManage: true);
        var request = Commit(withCreator: true, signCreator: false);

        var result = await _service.Withdraw(request, Context(services, CreatorIssuer));

        result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Changed);
        result.Current.ShouldBeNull();
        await _manager.DidNotReceive().TryAppendWithdrawal(_id, Arg.Any<(EventSequenceNumber, Guid, ulong)>(), Arg.Any<EventToAppend[]>(), Arg.Any<Identity>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_require_target_management_for_a_registration_without_a_creator(bool canManage)
    {
        await using var services = Services(canManage, enforce: false);
        var request = Commit(withCreator: false);

        var result = await _service.Withdraw(request, Context(services, CreatorIssuer));

        result.Outcome.ShouldEqual(canManage ? EventStoreSubscriptionWithdrawalOutcome.Withdrawn : EventStoreSubscriptionWithdrawalOutcome.Changed);
        result.Current.ShouldBeNull();
        if (!canManage)
        {
            await _manager.DidNotReceive().TryAppendWithdrawal(_id, Arg.Any<(EventSequenceNumber, Guid, ulong)>(), Arg.Any<EventToAppend[]>(), Arg.Any<Identity>());
        }
    }

    static IOptions<ChronicleOptions> OptionsFor(bool enforce) => Options.Create(new ChronicleOptions
    {
        Authentication = new() { Authority = CreatorIssuer, EnforceStoreEntitlements = enforce }
    });

    static CallContext Context(IServiceProvider services, string issuer) => new(new object(), new FakeServerCallContext(new DefaultHttpContext
    {
        RequestServices = services,
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", CreatorSubject, ClaimValueTypes.String, issuer)], "test"))
    }));

    static ServiceProvider Services(bool canManage, bool enforce = true)
    {
        var decisions = Substitute.For<IAuthorizationDecisions>();
        decisions.Decide(Arg.Any<ClaimsPrincipal>(), Arg.Any<Capability>(), Arg.Any<AuthorizationScope>()).Returns(call =>
        {
            var capability = call.Arg<Capability>();
            var scope = call.Arg<AuthorizationScope>();
            return !canManage && capability == WellKnownCapabilities.ManageEventStore
                ? AuthorizationDecision.Deny(AuthorizationReason.NotGranted, capability, scope)
                : AuthorizationDecision.Allow(AuthorizationReason.Granted, capability, scope);
        });
        return new ServiceCollection().AddLogging().AddSingleton(decisions).AddSingleton(OptionsFor(enforce)).BuildServiceProvider();
    }

    void Establish()
    {
        _service = new(_grainFactory, _storage, OptionsFor(enforce: true), _history.Serializer, _eventTypes, proof: _proof);
        _manager.GetTouch(_id).Returns((_activation, 0UL));
        _manager.TryAppendWithdrawal(_id, Arg.Any<(EventSequenceNumber, Guid, ulong)>(), Arg.Any<EventToAppend[]>(), Arg.Any<Identity>())
            .Returns(_ =>
            {
                _history.Commit(_id, new EventStoreSubscriptionRemoved());
                return true;
            });
    }

    WithdrawEventStoreSubscription Commit(bool withCreator, bool signCreator = true)
    {
        var registration = new EventStoreSubscriptionAdded("source", [_pin]);
        if (withCreator) registration = registration with { Creator = new PrincipalKey(CreatorIssuer, CreatorSubject) };
        if (withCreator && signCreator)
        {
            registration = EventStoreSubscriptionProvenance.Sign(
                _proof,
                "target",
                EventStoreNamespaceName.Default,
                _id.Value,
                EventSequenceNumber.BeforeFirst,
                registration);
        }

        var position = _history.Commit(_id, registration).Value;
        return new()
        {
            TargetEventStore = "target",
            Identifier = _id.Value,
            Revision = new() { SequenceNumber = position, LifetimeStart = position, ManagerActivationId = _activation.ToString("D") }
        };
    }
}
