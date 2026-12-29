// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_declaring_operations_that_do_not_fit_the_endpoint : Specification
{
    Exception _grpcOperationOnHttp;
    Exception _httpOperationOnGrpc;
    Exception _routeWithoutKey;
    Exception _malformedMethod;

    static void Build(Action<IExternalServiceBuilder> configure)
    {
        var builder = new ExternalServiceBuilder();
        configure(builder);
        builder.Build("a", "a");
    }

    void Because()
    {
        _grpcOperationOnHttp = Catch.Exception(() => Build(_ => _.Http("https://x").GrpcUpsert("Put", "a.B/C", "id")));
        _httpOperationOnGrpc = Catch.Exception(() => Build(_ => _.Grpc("https://x").HttpUpsert("Put", HttpMethod.Put, "/a/{key}")));
        _routeWithoutKey = Catch.Exception(() => Build(_ => _.Http("https://x").HttpUpsert("Put", HttpMethod.Put, "/a")));
        _malformedMethod = Catch.Exception(() => Build(_ => _.Grpc("https://x").GrpcUpsert("Put", "NoSlash", "id")));
    }

    [Fact] void should_refuse_a_grpc_operation_on_an_http_service() => _grpcOperationOnHttp.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_refuse_an_http_operation_on_a_grpc_service() => _httpOperationOnGrpc.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_refuse_a_route_without_the_key() => _routeWithoutKey.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_refuse_a_malformed_grpc_method() => _malformedMethod.ShouldBeOfExactType<InvalidOperationException>();
}
