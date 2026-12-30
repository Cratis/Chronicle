// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Contracts.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ExternalServices;
using StoredDefinition = Cratis.Chronicle.Concepts.ExternalServices.ExternalServiceDefinition;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalService;

public class when_handling_managed_identity : Specification
{
    StoredDefinition _saved;

    async Task Because()
    {
        var storage = Substitute.For<IStorage>();
        var definitions = Substitute.For<IExternalServiceDefinitionsStorage>();
        storage.GetEventStore("some-event-store").ExternalServices.Returns(definitions);
        definitions.Save(Arg.Do<StoredDefinition>(_ => _saved = _)).Returns(Task.CompletedTask);
        definitions.Has(Arg.Any<Concepts.ExternalServices.ExternalServiceId>()).Returns(false);
        await new AddExternalService("some-event-store", "some-id", "some-service", ExternalServiceEndpointType.Http, "https://example.com", AuthorizationType.ManagedIdentity, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, new Dictionary<string, string>(), string.Empty, 0, string.Empty, string.Empty, string.Empty, new Dictionary<string, string>())
        {
            ManagedIdentityClientId = "client",
            ManagedIdentityScope = "api://orders/.default"
        }.Handle(storage, Substitute.For<IExternalServiceSecrets>().PassingThrough());
    }

    [Fact] void should_store_the_managed_identity_without_a_secret() => _saved?.Endpoint.Http!.Authorization.AsT4.ShouldEqual(new Concepts.Security.ManagedIdentityAuthorization("client", "api://orders/.default"));
}
