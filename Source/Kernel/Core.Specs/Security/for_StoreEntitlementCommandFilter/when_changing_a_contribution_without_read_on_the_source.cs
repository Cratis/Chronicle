// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Security.for_StoreEntitlementCommandFilter;

public class when_changing_a_contribution_without_read_on_the_source : Specification
{
    public static TheoryData<object, bool> Commands => new()
    {
        { new ContributeToEventStoreSubscription("source", "target", "subscription", "owner", [new() { Id = "first", Generation = 1 }], EventGenerationDelivery.Compatibility, []), true },
        { new ContributeToEventStoreSubscription("source", "target", "subscription", "owner", [new() { Id = "first", Generation = 1 }], EventGenerationDelivery.Compatibility, []), false },
        { new ContributeToEventStoreSubscription("source", "target", "subscription", "owner", [new() { Id = "first", Generation = 1 }], EventGenerationDelivery.Pinned, []), false },
        { new WithdrawEventStoreSubscriptionContribution("source", "target", "subscription", "owner"), true },
        { new WithdrawEventStoreSubscriptionContribution("source", "target", "subscription", "owner"), false }
    };

    [Theory]
    [MemberData(nameof(Commands))]
    public async Task should_refuse_identically_before_the_source_is_looked_up(object command, bool sourceExists)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "caller")], "spec"));
        var decisions = Substitute.For<IAuthorizationDecisions>();
        decisions.Decide(Arg.Any<ClaimsPrincipal?>(), Arg.Any<Capability>(), Arg.Any<AuthorizationScope>()).Returns(call =>
        {
            var capability = call.Arg<Capability>();
            var scope = call.Arg<AuthorizationScope>();
            return scope.EventStore.Value == "target"
                ? AuthorizationDecision.Allow(AuthorizationReason.Granted, capability, scope)
                : AuthorizationDecision.Deny(AuthorizationReason.NotGranted, capability, scope);
        });
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(call => sourceExists || call.Arg<EventStoreName>().Value == "target");
        var grainFactory = Substitute.For<IGrainFactory>();
        var handler = Substitute.For<ICommandHandler>();
        var services = new ServiceCollection().AddLogging().AddOptions();
        services.Configure<ArcOptions>(_ => { });
        services.AddCratisArcCore();
        services.AddKernelSideCommandExtensionPoints();
        services.AddSingleton<IAuthorizationPolicyRuntime, AspNetAuthorizationPolicyRuntime>();
        var handlers = Substitute.For<ICommandHandlerProviders>();
        handlers.TryGetHandlerFor(Arg.Any<object>(), out Arg.Any<ICommandHandler>()).Returns(call =>
        {
            call[1] = handler;
            return true;
        });
        services.AddSingleton(handlers);
        services.AddSingleton(Options.Create(new Configuration.ChronicleOptions { Authentication = new Configuration.Authentication { EnforceStoreEntitlements = true } }));
        services.AddSingleton(decisions);
        services.AddSingleton(storage);
        services.AddSingleton(Substitute.For<IAdministratorPrivileges>());
        services.AddSingleton(grainFactory);
        var current = Substitute.For<ICurrentPrincipalAccessor>();
        current.Current.Returns(principal);
        services.AddSingleton(current);
        var http = new HttpContextAccessor();
        services.AddSingleton<IHttpContextAccessor>(http);
        services.AddChronicleAdministratorAuthorization();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var request = provider.CreateAsyncScope();
        http.HttpContext = new DefaultHttpContext { User = principal, RequestServices = request.ServiceProvider };

        var result = await provider.GetRequiredService<ICommandPipeline>().Execute(command);

        result.IsAuthorized.ShouldBeFalse();
        result.AuthorizationFailureReason.ShouldEqual(StoreEntitlementCommandFilter.Refused);
        result.IsValid.ShouldBeTrue();
        result.ExceptionMessages.ShouldBeEmpty();
        storage.ReceivedCalls().ShouldBeEmpty();
        grainFactory.ReceivedCalls().ShouldBeEmpty();
        handler.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(ICommandHandler.Handle)).ShouldBeFalse();
    }
}
