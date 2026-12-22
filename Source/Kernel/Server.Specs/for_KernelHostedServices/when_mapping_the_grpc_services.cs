// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Server.for_KernelHostedServices;

/// <summary>
/// A kernel service called while handling an HTTP request decides access for the caller of that request. The server has to
/// make the request reachable itself, or administrators are refused the System event store (#7056).
/// </summary>
[Collection("InProcessServices")]
public class when_mapping_the_grpc_services : given.an_unstarted_kernel_application
{
    HttpContext _request;
    HttpContext? _found;

    void Establish() => _request = new DefaultHttpContext();

    void Because()
    {
        _app.MapGrpcServices();
        var accessor = _app.Services.GetRequiredService<IHttpContextAccessor>();
        var previous = accessor.HttpContext;
        accessor.HttpContext = _request;
        try
        {
            _found = SystemStoreGuard.HttpContextFor(default);
        }
        finally
        {
            accessor.HttpContext = previous;
        }
    }

    [Fact] void should_find_the_current_request_for_a_call_made_in_process() => _found.ShouldEqual(_request);
}
