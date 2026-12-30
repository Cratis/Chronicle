// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_an_http_service_with_secrets : Specification
{
    ExternalServiceDefinition _result;

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Http("https://orders.example.com")
            .AllowWrites()
            .HttpUpsert("PutOrder", HttpMethod.Put, "/orders/{key}", _ => _
                .WithSecretHeader("X-Api-Key", "orders-api-key")
                .WithSecretHeader("X-Customer-Token", "customer-{key}-token")
                .WithSecretValue("client_secret", "orders-client-secret")
                .WithValue("source", "chronicle")
                .WithHeader("Accept", "application/json"));
        _result = builder.Build("OrdersApi", "OrdersApi");
    }

    ExternalServiceOperation Put => _result.Endpoint.Writes!.Operations["PutOrder"];

    [Fact] void should_declare_the_header_secret() => Put.HeaderSecrets["X-Api-Key"].ShouldEqual("orders-api-key");
    [Fact] void should_declare_a_per_instance_header_secret() => Put.HeaderSecrets["X-Customer-Token"].ShouldEqual("customer-{key}-token");
    [Fact] void should_declare_the_body_secret() => Put.BodySecrets["client_secret"].ShouldEqual("orders-client-secret");
    [Fact] void should_not_put_a_secret_name_among_the_fixed_headers() => Put.Headers.Keys.ShouldContainOnly("Accept");
    [Fact] void should_not_put_a_secret_name_among_the_fixed_values() => Put.BodyValues.Keys.ShouldContainOnly("source");
}
