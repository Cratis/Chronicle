// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.Filters;
using Cratis.Arc.Testing.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.ProjectionEditor.for_SaveProjectionWithInferredReadModel.given;

public abstract class a_caller_with_enforced_entitlements : Specification
{
    protected readonly SaveProjectionWithInferredReadModel _command =
        new("some-event-store", "some-namespace", "some declaration", "Some Read Model");
    protected readonly CommandScenario<SaveProjectionWithInferredReadModel> _scenario =
        ChronicleCommandScenario.For<SaveProjectionWithInferredReadModel>(isAdministrator: false);
    protected IReadModelsManager _readModels;

    protected abstract Capability GrantedCapability { get; }

    void Establish()
    {
        var scope = AuthorizationScope.ForNamespace(_command.EventStore, _command.Namespace);
        var decisions = Substitute.For<IAuthorizationDecisions>();
        decisions.Decide(Arg.Any<ClaimsPrincipal?>(), Arg.Any<Capability>(), Arg.Any<AuthorizationScope>()).Returns(call =>
        {
            var capability = call.Arg<Capability>();
            var addressedScope = call.Arg<AuthorizationScope>();
            return capability == GrantedCapability && addressedScope == scope
                ? AuthorizationDecision.Allow(AuthorizationReason.Granted, capability, addressedScope)
                : AuthorizationDecision.Deny(AuthorizationReason.NotGranted, capability, addressedScope);
        });

        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        _scenario.Services.AddSingleton(storage);

        _readModels = Substitute.For<IReadModelsManager>();
        _readModels.GetDefinitions().Returns(Array.Empty<ReadModelDefinition>());
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IReadModelsManager>(_command.EventStore.Value).Returns(_readModels);

        _scenario.Services.AddSingleton(decisions);
        _scenario.Services.AddSingleton(grainFactory);
        _scenario.Services.AddSingleton(Options.Create(new ChronicleOptions
        {
            Authentication = new Authentication { Enabled = true, EnforceStoreEntitlements = true }
        }));
        _scenario.Services.AddSingleton<IInstancesOf<ICommandFilter>>(services => new KnownInstancesOf<ICommandFilter>(
            new StoreEntitlementCommandFilter(),
            new FluentValidationFilter(services.GetRequiredService<IModelGraphValidator>())));
    }

    async Task Destroy() => await _scenario.DisposeAsync();
}
