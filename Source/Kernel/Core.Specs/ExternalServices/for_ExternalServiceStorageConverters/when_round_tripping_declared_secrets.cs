// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Mongo = Cratis.Chronicle.Storage.MongoDB.ExternalServices.ExternalServiceDefinitionConverters;
using Sql = Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices.ExternalServiceDefinitionConverters;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceStorageConverters;

public class when_round_tripping_declared_secrets : Specification
{
    ExternalServiceOperation _sql;
    ExternalServiceOperation _mongo;
    ExternalServiceOperation _contract;
    ExternalServiceOperation _readWithoutTheFields;

    void Because()
    {
        var http = new HttpEndpointConfiguration("http://orders", ExternalServiceAuthorization.None, new Dictionary<string, string>());
        var operation = new ExternalServiceOperation(
            ExternalServiceOperationRole.Upsert,
            "PUT",
            "/orders/{key}",
            HeaderSecrets: new Dictionary<string, string> { ["X-Api-Key"] = "orders-api-key", ["X-Customer-Token"] = "customer-{key}-token" },
            BodySecrets: new Dictionary<string, string> { ["client_secret"] = "orders-client-secret" });
        var definition = new ExternalServiceDefinition("o", "o", new(ExternalServiceEndpointType.Http, http, Writes: new(true, new Dictionary<string, ExternalServiceOperation> { ["Put"] = operation })));

        _sql = Sql.ToKernel(Sql.ToSql(definition)).Endpoint.Writes!.Operations["Put"];
        _mongo = Mongo.ToKernel(Mongo.ToMongoDB(definition)).Endpoint.Writes!.Operations["Put"];
        _contract = definition.ToContract().ToKernel().Endpoint.Writes!.Operations["Put"];

        // A definition stored before the fields existed has none, and reads as an operation that declares none.
        var plain = definition with { Endpoint = definition.Endpoint with { Writes = new(true, new Dictionary<string, ExternalServiceOperation> { ["Put"] = new(ExternalServiceOperationRole.Upsert, "PUT", "/orders/{key}") }) } };
        _readWithoutTheFields = Mongo.ToKernel(Mongo.ToMongoDB(plain)).Endpoint.Writes!.Operations["Put"];
    }

    [Fact] void should_preserve_the_declarations_in_sql() => Declares(_sql).ShouldBeTrue();
    [Fact] void should_preserve_the_declarations_in_mongodb() => Declares(_mongo).ShouldBeTrue();
    [Fact] void should_preserve_the_declarations_on_the_wire() => Declares(_contract).ShouldBeTrue();
    [Fact] void should_read_a_stored_operation_without_the_fields_as_declaring_none() => (_readWithoutTheFields.OperationHeaderSecrets.Count + _readWithoutTheFields.OperationBodySecrets.Count).ShouldEqual(0);

    static bool Declares(ExternalServiceOperation operation) =>
        operation.OperationHeaderSecrets["X-Api-Key"] == "orders-api-key" &&
        operation.OperationHeaderSecrets["X-Customer-Token"] == "customer-{key}-token" &&
        operation.OperationBodySecrets["client_secret"] == "orders-client-secret";
}
