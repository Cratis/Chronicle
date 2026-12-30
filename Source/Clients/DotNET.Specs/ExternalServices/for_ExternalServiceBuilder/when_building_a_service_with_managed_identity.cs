// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_a_service_with_managed_identity : Specification
{
    ExternalServiceDefinition _userAssigned;
    ExternalServiceDefinition _systemAssigned;
    ExternalServiceDefinition _replacingBearer;
    ExternalServiceDefinition _replacedByBearer;
    Exception _noScope;

    void Because()
    {
        _userAssigned = Build(_ => _.WithManagedIdentity("api://orders/.default", "client-id"));
        _systemAssigned = Build(_ => _.WithManagedIdentity("api://orders/.default"));
        _replacingBearer = Build(_ => _.WithBearerToken("token").WithManagedIdentity("api://orders/.default"));
        _replacedByBearer = Build(_ => _.WithManagedIdentity("api://orders/.default").WithBearerToken("token"));
        _noScope = Catch.Exception(() => new Chronicle.ExternalServices.ExternalServiceBuilder().WithManagedIdentity(" "));
    }

    static ExternalServiceDefinition Build(Func<Chronicle.ExternalServices.IExternalServiceBuilder, Chronicle.ExternalServices.IExternalServiceBuilder> configure)
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        configure(builder.Http("https://orders.example.com"));
        return builder.Build("Orders", "Orders");
    }

    [Fact] void should_carry_the_client_id() => _userAssigned.Endpoint.Http!.ManagedIdentity!.ClientId.ShouldEqual("client-id");
    [Fact] void should_carry_the_scope() => _userAssigned.Endpoint.Http!.ManagedIdentity!.Scope.ShouldEqual("api://orders/.default");
    [Fact] void should_not_carry_a_stored_secret() => _userAssigned.Endpoint.Http!.Authorization.ShouldBeNull();
    [Fact] void should_leave_the_client_id_empty_for_the_system_assigned_identity() => _systemAssigned.Endpoint.Http!.ManagedIdentity!.ClientId.ShouldBeEmpty();
    [Fact] void should_replace_an_earlier_bearer_token() => _replacingBearer.Endpoint.Http!.Authorization.ShouldBeNull();
    [Fact] void should_be_replaced_by_a_later_bearer_token() => _replacedByBearer.Endpoint.Http!.ManagedIdentity.ShouldBeNull();
    [Fact] void should_require_a_scope() => _noScope.ShouldBeOfExactType<ArgumentException>();
}
