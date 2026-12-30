// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Contracts.Security;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalService.given;

public class a_managed_identity_scenario : Specification
{
    protected readonly CommandScenario<AddExternalService> _scenario = ChronicleCommandScenario.For<AddExternalService>();
    protected IExternalServiceTargetPolicy _policy;
    protected CommandResult _result;

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        _scenario.Services.AddSingleton(storage);
        _policy = Substitute.For<IExternalServiceTargetPolicy>();
        _scenario.Services.AddSingleton(_policy);
    }

    protected static AddExternalService Command(string scope, string clientId = "client") =>
        new("some-event-store", "some-id", "some-service", ExternalServiceEndpointType.Http, "https://example.com", AuthorizationType.ManagedIdentity, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, new Dictionary<string, string>(), string.Empty, 0, string.Empty, string.Empty, string.Empty, new Dictionary<string, string>())
        {
            ManagedIdentityClientId = clientId,
            ManagedIdentityScope = scope
        };

    protected void Approve(bool allowed, string reason = "") =>
        _policy.CheckManagedIdentity(Arg.Any<Concepts.Security.ManagedIdentityAuthorization>(), Arg.Any<string>(), Arg.Any<EventStoreName?>()).Returns(new WebhookTargetValidation(allowed, reason));
}
