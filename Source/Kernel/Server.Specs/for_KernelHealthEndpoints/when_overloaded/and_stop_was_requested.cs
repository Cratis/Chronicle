// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Server.for_KernelHealthEndpoints.given;

namespace Cratis.Chronicle.Server.for_KernelHealthEndpoints.when_overloaded;

public class and_stop_was_requested : a_kernel_host_with_health_endpoints
{
    Task Because() => RequestWhileOverloaded("/health/ready", stopping: true);

    [Fact] void should_take_the_kernel_out_of_rotation() => _statusCode.ShouldEqual(HttpStatusCode.ServiceUnavailable);
    [Fact] void should_report_unhealthy() => _body.Split('\n')[0].ShouldEqual("Unhealthy");
}
