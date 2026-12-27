// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Identities;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Identity = Cratis.Chronicle.Concepts.Identities.Identity;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.given;

/// <summary>
/// The shared host when the application turns <see cref="ArcOptions.RequireAuthenticationByDefault"/> on. It serves the
/// kernel's real commands and queries next to the application's, with the kernel's own authorization policies.
/// </summary>
public class a_host_shared_with_an_application_requiring_authentication : a_host_shared_with_an_application
{
    protected const string EventStore = "shop";
    protected const string Namespace = "Default";
    protected const string IdentitySubject = "identity-subject";
    protected const string AdministratorRole = "administrator";

    protected IIdentityStorage _identities;
    protected IGrainFactory _grainFactory;

    protected virtual bool? RequireAuthenticationByDefault => true;

    protected override void ConfigureArc(ArcOptions options)
    {
        options.Artifacts.Include(typeof(WellKnownServices).Assembly);
        options.RequireAuthenticationByDefault = RequireAuthenticationByDefault;
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        _identities = Substitute.For<IIdentityStorage>();
        _identities.GetAll().Returns(Task.FromResult<IEnumerable<Identity>>([new(IdentitySubject, "Jane")]));
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(EventStore).Returns(true);
        storage.System.Users.GetById(Arg.Any<Concepts.Security.UserId>()).Returns(new Storage.Security.User());
        storage.GetEventStore(EventStore).GetNamespace(Namespace).Identities.Returns(_identities);
        var casing = Substitute.For<INamespaceCasing>();
        casing.Canonicalize(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>()).Returns(call => call.Arg<EventStoreNamespaceName>());
        var decisions = Substitute.For<IAuthorizationDecisions>();
        decisions.Decide(Arg.Any<ClaimsPrincipal?>(), Arg.Any<Capability>(), Arg.Any<AuthorizationScope>()).Returns(call =>
            call.Arg<ClaimsPrincipal?>()?.IsInRole(AdministratorRole) is true
                ? AuthorizationDecision.Allow(AuthorizationReason.Granted, call.Arg<Capability>(), call.Arg<AuthorizationScope>())
                : AuthorizationDecision.Deny(AuthorizationReason.NotGranted, call.Arg<Capability>(), call.Arg<AuthorizationScope>()));
        _grainFactory = Substitute.For<IGrainFactory>();

        services.AddSingleton(new InProcessKernelHost());
        services.AddSingleton(Options.Create(new ChronicleOptions()));
        services.AddSingleton<IAuthorizationPolicyRuntime, AspNetAuthorizationPolicyRuntime>();
        services.AddSingleton(decisions);
        services.AddChronicleAdministratorAuthorization();
        services.AddSingleton(storage);
        services.AddSingleton(casing);
        services.AddSingleton(_grainFactory);

        // Arc also looks for queries on MVC controllers; this host has none.
        var controllers = Substitute.For<IActionDescriptorCollectionProvider>();
        controllers.ActionDescriptors.Returns(new ActionDescriptorCollection([], 0));
        services.AddSingleton(controllers);
    }

    protected IDisposable SignIn(params string[] roles) =>
        _provider.GetRequiredService<ICurrentPrincipalOverride>().BeginScope(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "caller"), .. roles.Select(role => new Claim(ClaimTypes.Role, role))],
            "spec")));

    protected async Task<CommandResult> Execute(object command)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await _pipeline.Execute(command, scope.ServiceProvider);
    }

    protected async Task<QueryResult> Perform<TReadModel>(string query, QueryArguments arguments)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IQueryPipeline>().Perform(
            $"{typeof(TReadModel).FullName}.{query}",
            arguments,
            Paging.NotPaged,
            Sorting.None,
            scope.ServiceProvider,
            TestContext.Current.CancellationToken);
    }
}
