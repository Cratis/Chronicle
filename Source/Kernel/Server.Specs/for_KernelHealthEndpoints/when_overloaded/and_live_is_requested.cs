// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Server.for_KernelHealthEndpoints.given;

namespace Cratis.Chronicle.Server.for_KernelHealthEndpoints.when_overloaded;

public class and_live_is_requested : a_kernel_host_with_health_endpoints
{
    HttpStatusCode _stoppingStatusCode;

    async Task Because()
    {
        await RequestWhileOverloaded("/health/live", stopping: false);
        var running = _statusCode;
        await RequestWhileOverloaded("/health/live", stopping: true);
        _stoppingStatusCode = _statusCode;
        _statusCode = running;
    }

    [Fact] void should_be_alive_while_running() => _statusCode.ShouldEqual(HttpStatusCode.OK);
    [Fact] void should_be_alive_while_stopping() => _stoppingStatusCode.ShouldEqual(HttpStatusCode.OK);
}
