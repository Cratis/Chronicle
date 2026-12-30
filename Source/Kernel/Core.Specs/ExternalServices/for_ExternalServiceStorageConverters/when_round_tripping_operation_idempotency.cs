// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Mongo = Cratis.Chronicle.Storage.MongoDB.ExternalServices.ExternalServiceDefinitionConverters;
using Sql = Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices.ExternalServiceDefinitionConverters;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceStorageConverters;

public class when_round_tripping_operation_idempotency : Specification
{
    IReadOnlyDictionary<string, ExternalServiceOperation> _sql;
    IReadOnlyDictionary<string, ExternalServiceOperation> _mongo;

    void Because()
    {
        var http = new HttpEndpointConfiguration("http://customers", ExternalServiceAuthorization.None, new Dictionary<string, string>());
        var writes = new ExternalServiceWrites(true, new Dictionary<string, ExternalServiceOperation>
        {
            ["Idempotent"] = new(ExternalServiceOperationRole.Upsert, "POST", "/a/{key}", Idempotency: ExternalServiceOperationIdempotency.Idempotent),
            ["NotIdempotent"] = new(ExternalServiceOperationRole.Upsert, "PUT", "/b/{key}", Idempotency: ExternalServiceOperationIdempotency.NotIdempotent),
            ["Unstated"] = new(ExternalServiceOperationRole.Remove, "DELETE", "/c/{key}")
        });
        var definition = new ExternalServiceDefinition("c", "c", new(ExternalServiceEndpointType.Http, http, Writes: writes));
        _sql = Sql.ToKernel(Sql.ToSql(definition)).Endpoint.Writes!.Operations;
        _mongo = Mongo.ToKernel(Mongo.ToMongoDB(definition)).Endpoint.Writes!.Operations;
    }

    [Fact] void should_preserve_idempotent_in_sql() => _sql["Idempotent"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Idempotent);
    [Fact] void should_preserve_not_idempotent_in_sql() => _sql["NotIdempotent"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.NotIdempotent);
    [Fact] void should_keep_unstated_unspecified_in_sql() => _sql["Unstated"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Unspecified);
    [Fact] void should_preserve_idempotent_in_mongodb() => _mongo["Idempotent"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Idempotent);
    [Fact] void should_preserve_not_idempotent_in_mongodb() => _mongo["NotIdempotent"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.NotIdempotent);
    [Fact] void should_keep_unstated_unspecified_in_mongodb() => _mongo["Unstated"].Idempotency.ShouldEqual(ExternalServiceOperationIdempotency.Unspecified);
}
