// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Events.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Sequences;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Services.for_CommandExecutor;

public class when_appending_a_kernel_type_through_arc : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_discover_the_guard_in_the_model_bound_and_grpc_command_paths(bool registryHasClientRow)
    {
        var type = typeof(EventRevised).GetEventType();
        var command = new Append("store", "Default", EventSequenceId.System, "source", "Default", "All", "Default", new(type.Id.Value, 1, false), "{}");
        await using var provider = CreateServices(type, registryHasClientRow);
        await using var request = provider.CreateAsyncScope();
        var http = provider.GetRequiredService<IHttpContextAccessor>();
        http.HttpContext = new DefaultHttpContext { User = Caller(), RequestServices = request.ServiceProvider };
        var pipeline = request.ServiceProvider.GetRequiredService<ICommandPipeline>();

        var modelBound = await pipeline.Execute(command);
        var grpc = await CommandExecutor.Execute<AppendResult, object>(pipeline, command, _ => new object());

        modelBound.IsAuthorized.ShouldBeTrue();
        modelBound.IsValid.ShouldBeFalse();
        modelBound.ValidationResults.Single().Members.ShouldContainOnly(["eventType"]);
        modelBound.ExceptionMessages.ShouldBeEmpty();
        grpc.IsAuthorized.ShouldBeTrue();
        grpc.ValidationResults.Single().Members.ShouldContainOnly(["eventType"]);
        grpc.ExceptionMessages.ShouldBeEmpty();
    }

    static ServiceProvider CreateServices(Concepts.Events.EventType kernel, bool registryHasClientRow)
    {
        var services = new ServiceCollection().AddLogging().AddOptions();
        services.Configure<ArcOptions>(_ => { });
        services.AddCratisArcCore();
        services.AddKernelSideCommandExtensionPointsForKernelCommands();
        services.AddSingleton<IAuthorizationPolicyRuntime, AspNetAuthorizationPolicyRuntime>();
        services.AddChronicleAdministratorAuthorization();
        var handlers = Substitute.For<ICommandHandlerProviders>();
        handlers.TryGetHandlerFor(Arg.Any<object>(), out Arg.Any<ICommandHandler>()).Returns(call =>
        {
            call[1] = Substitute.For<ICommandHandler>();
            return true;
        });
        services.AddSingleton(handlers);
        var decisions = Substitute.For<IAuthorizationDecisions>();
        decisions.Decide(Arg.Any<ClaimsPrincipal?>(), Arg.Any<Capability>(), Arg.Any<AuthorizationScope>()).Returns(call =>
            AuthorizationDecision.Deny(AuthorizationReason.NotGranted, call.Arg<Capability>(), call.Arg<AuthorizationScope>()));
        services.AddSingleton(decisions);
        services.AddSingleton(Substitute.For<IAdministratorPrivileges>());
        services.AddSingleton(Substitute.For<IGrainFactory>());
        var current = Substitute.For<ICurrentPrincipalAccessor>();
        current.Current.Returns(Caller());
        services.AddSingleton(current);
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
        services.AddSingleton(CreateStorage(kernel, registryHasClientRow));
        var casing = Substitute.For<INamespaceCasing>();
        casing.Canonicalize(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>()).Returns(call => call.Arg<EventStoreNamespaceName>());
        services.AddSingleton(casing);
        return services.BuildServiceProvider();
    }

    static ClaimsPrincipal Caller() => new(new ClaimsIdentity([new Claim("sub", "caller")], "spec"));

    static IStorage CreateStorage(Concepts.Events.EventType kernel, bool registryHasClientRow)
    {
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        IEnumerable<EventTypeSchema> rows = registryHasClientRow ? [new(kernel, EventTypeOwner.Client, EventTypeSource.Code, new JsonSchema())] : [];
        storage.GetEventStore("store").EventTypes.GetFor(Arg.Any<IEnumerable<EventTypeId>>()).Returns(rows);
        return storage;
    }
}
