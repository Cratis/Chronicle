// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Services.Clients;
using Grpc.AspNetCore.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using ProtoBuf.Grpc.Server;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_mapping_the_code_first_connection_service : Specification
{
    WebApplication _app;
    GrpcMethodMetadata?[] _methods;

    void Establish()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddCodeFirstGrpc();
        _app = builder.Build();
    }

    void Because()
    {
        _app.MapGrpcService<ConnectionService>();
        _methods = ((IEndpointRouteBuilder)_app).DataSources.SelectMany(_ => _.Endpoints)
            .Select(_ => _.Metadata.GetMetadata<GrpcMethodMetadata>()).ToArray();
    }

    [Fact] void should_expose_the_connect_rpc_in_endpoint_metadata() =>
        _methods.Any(_ => _?.ServiceType == typeof(ConnectionService) && _.Method.Name == nameof(ConnectionService.Connect)).ShouldBeTrue();

    async Task Destroy() => await _app.DisposeAsync();
}
