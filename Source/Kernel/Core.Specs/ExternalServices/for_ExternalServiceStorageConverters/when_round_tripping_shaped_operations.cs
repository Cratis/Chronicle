// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Mongo = Cratis.Chronicle.Storage.MongoDB.ExternalServices.ExternalServiceDefinitionConverters;
using Sql = Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices.ExternalServiceDefinitionConverters;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceStorageConverters;

public class when_round_tripping_shaped_operations : Specification
{
    ExternalServiceOperation _sql;
    ExternalServiceOperation _mongo;
    ExternalServiceOperation _contract;

    void Because()
    {
        var http = new HttpEndpointConfiguration("http://members", ExternalServiceAuthorization.None, new Dictionary<string, string>());
        var operation = new ExternalServiceOperation(
            ExternalServiceOperationRole.Read,
            "PATCH",
            "/groups/{group}/members/{member}",
            Body: ExternalServiceOperationBody.Patch,
            BodyMap: new Dictionary<string, string> { ["display_name"] = "DisplayName" },
            BodyOmit: ["Id"],
            BodyValues: new Dictionary<string, string> { ["password"] = "{env:MEMBER_PASSWORD}" },
            ResponsePath: "items",
            ResponseMatch: new Dictionary<string, string> { ["id"] = "{member}" });
        var definition = new ExternalServiceDefinition("m", "m", new(ExternalServiceEndpointType.Http, http, Writes: new(true, new Dictionary<string, ExternalServiceOperation> { ["Patch"] = operation })));

        _sql = Sql.ToKernel(Sql.ToSql(definition)).Endpoint.Writes!.Operations["Patch"];
        _mongo = Mongo.ToKernel(Mongo.ToMongoDB(definition)).Endpoint.Writes!.Operations["Patch"];
        _contract = definition.ToContract().ToKernel().Endpoint.Writes!.Operations["Patch"];
    }

    [Fact] void should_preserve_the_shape_in_sql() => AllShaped(_sql).ShouldBeTrue();
    [Fact] void should_preserve_the_shape_in_mongodb() => AllShaped(_mongo).ShouldBeTrue();
    [Fact] void should_preserve_the_shape_on_the_wire() => AllShaped(_contract).ShouldBeTrue();

    static bool AllShaped(ExternalServiceOperation operation) =>
        operation.Body == ExternalServiceOperationBody.Patch &&
        operation.OperationBodyMap["display_name"] == "DisplayName" &&
        operation.OperationBodyOmit.Single() == "Id" &&
        operation.OperationBodyValues["password"] == "{env:MEMBER_PASSWORD}" &&
        operation.ResponsePath == "items" &&
        operation.OperationResponseMatch["id"] == "{member}";
}
