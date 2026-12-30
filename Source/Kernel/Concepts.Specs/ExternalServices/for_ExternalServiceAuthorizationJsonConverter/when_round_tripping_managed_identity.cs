// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Concepts.ExternalServices.for_ExternalServiceAuthorizationJsonConverter;

public class when_round_tripping_managed_identity : Specification
{
    ExternalServiceAuthorization _result;
    ExternalServiceAuthorization _systemAssigned;
    string _json;

    void Because()
    {
        ExternalServiceAuthorization authorization = new ManagedIdentityAuthorization("client", "api://resource/.default");
        _json = JsonSerializer.Serialize(authorization);
        _result = JsonSerializer.Deserialize<ExternalServiceAuthorization>(_json)!;
        _systemAssigned = JsonSerializer.Deserialize<ExternalServiceAuthorization>(JsonSerializer.Serialize((ExternalServiceAuthorization)new ManagedIdentityAuthorization(string.Empty, "api://resource/.default")))!;
    }

    [Fact] void should_preserve_the_client_id() => _result.AsT4.ClientId.Value.ShouldEqual("client");
    [Fact] void should_preserve_the_scope() => _result.AsT4.Scope.Value.ShouldEqual("api://resource/.default");
    [Fact] void should_preserve_the_system_assigned_identity() => _systemAssigned.AsT4.ClientId.Value.ShouldBeEmpty();
    [Fact] void should_write_the_discriminator() => _json.ShouldContain("managedIdentity");
    [Fact] void should_not_write_a_secret() => _json.ShouldNotContain("secret");
}
