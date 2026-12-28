// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceContractConverters;

public class when_round_tripping_a_service_with_writes : Specification
{
    ExternalServiceDefinition _result;
    ExternalServiceDefinition _readOnly;

    void Because()
    {
        var http = new HttpEndpointConfiguration("http://customers", ExternalServiceAuthorization.None, new Dictionary<string, string>());
        var writes = new ExternalServiceWrites(true, new Dictionary<string, ExternalServiceOperation>
        {
            ["Put"] = new(ExternalServiceOperationRole.Upsert, "PUT", "/customers/{key}", new Dictionary<string, string> { ["X-Version"] = "2" }),
            ["Delete"] = new(ExternalServiceOperationRole.Remove, "DELETE", "/customers/{key}", Body: ExternalServiceOperationBody.None),
            ["Get"] = new(ExternalServiceOperationRole.Read, "GET", "/customers/{key}")
        });
        _result = new ExternalServiceDefinition("c", "c", new(ExternalServiceEndpointType.Http, http, Writes: writes)).ToContract().ToKernel();
        _readOnly = new ExternalServiceDefinition("c", "c", new(ExternalServiceEndpointType.Http, http)).ToContract().ToKernel();
    }

    [Fact] void should_preserve_the_permission() => _result.Endpoint.Writes!.AllowWrites.ShouldBeTrue();
    [Fact] void should_preserve_all_operations() => _result.Endpoint.Writes!.Operations.Count.ShouldEqual(3);
    [Fact] void should_preserve_the_role() => _result.Endpoint.Writes!.Operations["Put"].Role.ShouldEqual(ExternalServiceOperationRole.Upsert);
    [Fact] void should_preserve_the_route() => _result.Endpoint.Writes!.Operations["Put"].Route.ShouldEqual("/customers/{key}");
    [Fact] void should_preserve_the_headers() => _result.Endpoint.Writes!.Operations["Put"].OperationHeaders["X-Version"].ShouldEqual("2");
    [Fact] void should_preserve_the_body() => _result.Endpoint.Writes!.Operations["Delete"].Body.ShouldEqual(ExternalServiceOperationBody.None);
    [Fact] void should_keep_a_read_only_service_read_only() => _readOnly.Endpoint.Writes.ShouldBeNull();
}
