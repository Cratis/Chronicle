// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_a_grpc_service_with_stated_idempotency : Specification
{
    ExternalServiceDefinition _result;

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Grpc("https://customers.example.com")
            .AllowWrites()
            .GrpcUpsert("Put", "customers.Customers/Put", "id", ExternalServiceIdempotency.Idempotent, "customer")
            .GrpcRemove("Delete", "customers.Customers/Delete", "id", ExternalServiceIdempotency.NotIdempotent)
            .GrpcRead("Get", "customers.Customers/Get", "id")
            .GrpcUpsert("Legacy", "customers.Customers/Legacy", "id");
        _result = builder.Build("CustomersGrpc", "CustomersGrpc");
    }

    [Fact] void should_state_the_upsert_idempotent() => _result.Endpoint.Writes!.Operations["Put"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Idempotent);
    [Fact] void should_keep_the_body_field_of_the_upsert() => _result.Endpoint.Writes!.Operations["Put"].BodyField.ShouldEqual("customer");
    [Fact] void should_state_the_remove_not_idempotent() => _result.Endpoint.Writes!.Operations["Delete"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.NotIdempotent);
    [Fact] void should_leave_a_read_unspecified() => _result.Endpoint.Writes!.Operations["Get"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Unspecified);
    [Fact] void should_keep_an_operation_declared_without_a_choice_working_and_unspecified() => _result.Endpoint.Writes!.Operations["Legacy"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Unspecified);
}
