// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Mongo = Cratis.Chronicle.Storage.MongoDB.ExternalServices.ExternalServiceDefinitionConverters;
using Sql = Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices.ExternalServiceDefinitionConverters;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceStorageConverters;

public class when_round_tripping_a_grpc_service_with_a_descriptor : Specification
{
    readonly byte[] _descriptorSet = [1, 2, 3, 4, 5];
    ExternalServiceDefinition _sql;
    ExternalServiceDefinition _mongo;
    ExternalServiceDefinition _sqlReflection;
    ExternalServiceDefinition _mongoReflection;

    void Because()
    {
        var http = new HttpEndpointConfiguration("http://spectrum:50051", ExternalServiceAuthorization.None, new Dictionary<string, string>());
        var described = new ExternalServiceDefinition("spectrum", "Spectrum", new ExternalServiceEndpoint(ExternalServiceEndpointType.Grpc, http, Schema: new GrpcSchema(GrpcSchemaSource.Descriptor, _descriptorSet)));
        var plain = new ExternalServiceDefinition("spectrum", "Spectrum", new ExternalServiceEndpoint(ExternalServiceEndpointType.Grpc, http));

        _sql = Sql.ToKernel(Sql.ToSql(described));
        _mongo = Mongo.ToKernel(Mongo.ToMongoDB(described));
        _sqlReflection = Sql.ToKernel(Sql.ToSql(plain));
        _mongoReflection = Mongo.ToKernel(Mongo.ToMongoDB(plain));
    }

    [Fact] void should_preserve_the_descriptor_set_in_sql() => _sql.Endpoint.Schema!.FileDescriptorSet.ShouldEqual(_descriptorSet);
    [Fact] void should_preserve_the_descriptor_set_in_mongodb() => _mongo.Endpoint.Schema!.FileDescriptorSet.ShouldEqual(_descriptorSet);
    [Fact] void should_preserve_the_source_in_sql() => _sql.Endpoint.Schema!.IsDescriptor.ShouldBeTrue();
    [Fact] void should_preserve_the_source_in_mongodb() => _mongo.Endpoint.Schema!.IsDescriptor.ShouldBeTrue();
    [Fact] void should_keep_a_service_without_a_schema_on_reflection_in_sql() => _sqlReflection.Endpoint.Schema.ShouldBeNull();
    [Fact] void should_keep_a_service_without_a_schema_on_reflection_in_mongodb() => _mongoReflection.Endpoint.Schema.ShouldBeNull();
}
