// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceContractConverters;

public class when_round_tripping_managed_identity : Specification
{
    ExternalServiceDefinition _original;
    ExternalServiceDefinition _result;
    Contracts.ExternalServices.HttpEndpointConfiguration _contract;
    ExternalService _readModel;

    void Establish() => _original = new ExternalServiceDefinition(
        "Orders",
        "Orders",
        new ExternalServiceEndpoint(
            ExternalServiceEndpointType.Http,
            Http: new HttpEndpointConfiguration("https://orders.example", new ManagedIdentityAuthorization("client", "api://orders/.default"), new Dictionary<string, string>())));

    void Because()
    {
        var contract = _original.ToContract();
        _contract = contract.Endpoint.Http!;
        _result = contract.ToKernel();
        _readModel = _original.ToReadModel();
    }

    [Fact] void should_carry_the_identity_on_the_wire_without_a_secret() => (_contract.ManagedIdentity!.ClientId, _contract.ManagedIdentity.Scope).ShouldEqual(("client", "api://orders/.default"));
    [Fact] void should_not_carry_another_authorization_on_the_wire() => _contract.Authorization.ShouldBeNull();
    [Fact] void should_preserve_the_identity() => _result.Endpoint.Http!.Authorization.AsT4.ShouldEqual(new ManagedIdentityAuthorization("client", "api://orders/.default"));
    [Fact] void should_report_the_authorization_type_of_the_service() => _readModel.AuthorizationType.ShouldEqual(Contracts.Security.AuthorizationType.ManagedIdentity);
}
