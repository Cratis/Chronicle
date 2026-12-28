// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_an_http_service_with_operations : Specification
{
    ExternalServiceDefinition _result;

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Http("https://customers.example.com")
            .AllowWrites()
            .HttpUpsert("PutCustomer", HttpMethod.Put, "/customers/{key}", _ => _.WithHeader("X-Api-Version", "2"))
            .HttpRemove("DeleteCustomer", HttpMethod.Delete, "/customers/{key}", _ => _.WithoutBody())
            .HttpRead("GetCustomer", HttpMethod.Get, "/customers/{key}");
        _result = builder.Build("CustomersApi", "CustomersApi");
    }

    [Fact] void should_allow_writes() => _result.Endpoint.Writes!.AllowWrites.ShouldBeTrue();
    [Fact] void should_have_three_operations() => _result.Endpoint.Writes!.Operations.Count.ShouldEqual(3);
    [Fact] void should_declare_the_upsert() => _result.Endpoint.Writes!.Operations["PutCustomer"].Role.ShouldEqual(ExternalServiceOperationRole.Upsert);
    [Fact] void should_carry_the_verb() => _result.Endpoint.Writes!.Operations["PutCustomer"].Method.ShouldEqual("PUT");
    [Fact] void should_carry_the_route() => _result.Endpoint.Writes!.Operations["PutCustomer"].Route.ShouldEqual("/customers/{key}");
    [Fact] void should_carry_the_headers() => _result.Endpoint.Writes!.Operations["PutCustomer"].Headers["X-Api-Version"].ShouldEqual("2");
    [Fact] void should_send_the_read_model_by_default() => _result.Endpoint.Writes!.Operations["PutCustomer"].Body.ShouldEqual(ExternalServiceOperationBody.ReadModel);
    [Fact] void should_send_no_body_when_asked() => _result.Endpoint.Writes!.Operations["DeleteCustomer"].Body.ShouldEqual(ExternalServiceOperationBody.Empty);
    [Fact] void should_declare_the_read() => _result.Endpoint.Writes!.Operations["GetCustomer"].Role.ShouldEqual(ExternalServiceOperationRole.Read);
}
