// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Mongo = Cratis.Chronicle.Storage.MongoDB.ExternalServices.ExternalServiceDefinitionConverters;
using Sql = Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices.ExternalServiceDefinitionConverters;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceStorageConverters;

public class when_round_tripping_a_service_with_writes : Specification
{
    ExternalServiceDefinition _sql;
    ExternalServiceDefinition _mongo;
    ExternalServiceDefinition _sqlReadOnly;
    ExternalServiceDefinition _mongoReadOnly;

    void Because()
    {
        var http = new HttpEndpointConfiguration("http://customers", ExternalServiceAuthorization.None, new Dictionary<string, string>());
        var writes = new ExternalServiceWrites(true, new Dictionary<string, ExternalServiceOperation>
        {
            ["Put"] = new(ExternalServiceOperationRole.Upsert, "PUT", "/customers/{key}", new Dictionary<string, string> { ["X-Version"] = "2" }),
            ["PutGrpc"] = new(ExternalServiceOperationRole.Upsert, "customers.Customers/Put", KeyField: "id", BodyField: "customer"),
            ["Delete"] = new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}", Body: ExternalServiceOperationBody.None)
        });
        var definition = new ExternalServiceDefinition("c", "c", new(ExternalServiceEndpointType.Http, http, Writes: writes));
        var readOnly = new ExternalServiceDefinition("c", "c", new(ExternalServiceEndpointType.Http, http));

        _sql = Sql.ToKernel(Sql.ToSql(definition));
        _mongo = Mongo.ToKernel(Mongo.ToMongoDB(definition));
        _sqlReadOnly = Sql.ToKernel(Sql.ToSql(readOnly));
        _mongoReadOnly = Mongo.ToKernel(Mongo.ToMongoDB(readOnly));
    }

    [Fact] void should_preserve_the_permission_in_sql() => _sql.Endpoint.Writes!.AllowWrites.ShouldBeTrue();
    [Fact] void should_preserve_the_permission_in_mongodb() => _mongo.Endpoint.Writes!.AllowWrites.ShouldBeTrue();
    [Fact] void should_preserve_the_http_operation_in_sql() => _sql.Endpoint.Writes!.Operations["Put"].ShouldEqualOperation("PUT", "/customers/{key}");
    [Fact] void should_preserve_the_http_operation_in_mongodb() => _mongo.Endpoint.Writes!.Operations["Put"].ShouldEqualOperation("PUT", "/customers/{key}");
    [Fact] void should_preserve_the_headers_in_sql() => _sql.Endpoint.Writes!.Operations["Put"].OperationHeaders["X-Version"].ShouldEqual("2");
    [Fact] void should_preserve_the_grpc_fields_in_sql() => _sql.Endpoint.Writes!.Operations["PutGrpc"].BodyField.ShouldEqual("customer");
    [Fact] void should_preserve_the_grpc_fields_in_mongodb() => _mongo.Endpoint.Writes!.Operations["PutGrpc"].KeyField.ShouldEqual("id");
    [Fact] void should_preserve_the_body_in_sql() => _sql.Endpoint.Writes!.Operations["Delete"].Body.ShouldEqual(ExternalServiceOperationBody.None);
    [Fact] void should_keep_a_read_only_service_read_only_in_sql() => _sqlReadOnly.Endpoint.Writes.ShouldBeNull();
    [Fact] void should_keep_a_read_only_service_read_only_in_mongodb() => _mongoReadOnly.Endpoint.Writes.ShouldBeNull();
}

static class OperationAssertions
{
    public static void ShouldEqualOperation(this ExternalServiceOperation operation, string method, string route)
    {
        operation.Method.ShouldEqual(method);
        operation.Route.ShouldEqual(route);
    }
}
