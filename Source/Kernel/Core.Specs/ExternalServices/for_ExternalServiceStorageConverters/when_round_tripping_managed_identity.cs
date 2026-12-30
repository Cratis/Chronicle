// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;
using Mongo = Cratis.Chronicle.Storage.MongoDB.ExternalServices.ExternalServiceDefinitionConverters;
using Sql = Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices.ExternalServiceDefinitionConverters;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceStorageConverters;

public class when_round_tripping_managed_identity : Specification
{
    ExternalServiceAuthorization _sql;
    ExternalServiceAuthorization _mongo;
    ExternalServiceAuthorization _sqlSystemAssigned;
    ExternalServiceAuthorization _mongoSystemAssigned;
    ExternalServiceAuthorization _sqlNone;

    static ExternalServiceDefinition Definition(ExternalServiceAuthorization authorization) =>
        new("o", "o", new(ExternalServiceEndpointType.Http, new HttpEndpointConfiguration("https://orders.example", authorization, new Dictionary<string, string>())));

    void Because()
    {
        var identified = Definition(new ManagedIdentityAuthorization("client", "api://orders/.default"));
        var systemAssigned = Definition(new ManagedIdentityAuthorization(string.Empty, "api://orders/.default"));
        _sql = Sql.ToKernel(Sql.ToSql(identified)).Endpoint.Http!.Authorization;
        _mongo = Mongo.ToKernel(Mongo.ToMongoDB(identified)).Endpoint.Http!.Authorization;
        _sqlSystemAssigned = Sql.ToKernel(Sql.ToSql(systemAssigned)).Endpoint.Http!.Authorization;
        _mongoSystemAssigned = Mongo.ToKernel(Mongo.ToMongoDB(systemAssigned)).Endpoint.Http!.Authorization;
        _sqlNone = Sql.ToKernel(Sql.ToSql(Definition(ExternalServiceAuthorization.None))).Endpoint.Http!.Authorization;
    }

    [Fact] void should_preserve_the_identity_in_sql() => _sql.AsT4.ShouldEqual(new ManagedIdentityAuthorization("client", "api://orders/.default"));
    [Fact] void should_preserve_the_identity_in_mongodb() => _mongo.AsT4.ShouldEqual(new ManagedIdentityAuthorization("client", "api://orders/.default"));
    [Fact] void should_preserve_the_system_assigned_identity_in_sql() => _sqlSystemAssigned.AsT4.ShouldEqual(new ManagedIdentityAuthorization(string.Empty, "api://orders/.default"));
    [Fact] void should_preserve_the_system_assigned_identity_in_mongodb() => _mongoSystemAssigned.AsT4.ShouldEqual(new ManagedIdentityAuthorization(string.Empty, "api://orders/.default"));
    [Fact] void should_not_read_an_unauthorized_service_as_managed_identity_in_sql() => _sqlNone.IsT3.ShouldBeTrue();
}
