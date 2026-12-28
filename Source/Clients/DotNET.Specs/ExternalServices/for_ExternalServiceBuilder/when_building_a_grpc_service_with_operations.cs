// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_a_grpc_service_with_operations : Specification
{
    ExternalServiceDefinition _result;

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Grpc("https://customers.example.com")
            .AllowWrites()
            .GrpcUpsert("Put", "customers.Customers/Put", "id", "customer")
            .GrpcRemove("Delete", "customers.Customers/Delete", "id")
            .GrpcRead("Get", "customers.Customers/Get", "id");
        _result = builder.Build("CustomersGrpc", "CustomersGrpc");
    }

    [Fact] void should_allow_writes() => _result.Endpoint.Writes!.AllowWrites.ShouldBeTrue();
    [Fact] void should_carry_the_method() => _result.Endpoint.Writes!.Operations["Put"].Method.ShouldEqual("customers.Customers/Put");
    [Fact] void should_carry_the_key_field() => _result.Endpoint.Writes!.Operations["Put"].KeyField.ShouldEqual("id");
    [Fact] void should_carry_the_body_field() => _result.Endpoint.Writes!.Operations["Put"].BodyField.ShouldEqual("customer");
    [Fact] void should_declare_the_removal() => _result.Endpoint.Writes!.Operations["Delete"].Role.ShouldEqual(ExternalServiceOperationRole.Remove);
    [Fact] void should_declare_the_read() => _result.Endpoint.Writes!.Operations["Get"].Role.ShouldEqual(ExternalServiceOperationRole.Read);
}
