// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Server.for_KernelHealthEndpoints.given;

namespace Cratis.Chronicle.Server.for_KernelHealthEndpoints.when_overloaded;

public class and_ready_is_requested : a_kernel_host_with_health_endpoints
{
    Task Because() => RequestWhileOverloaded("/health/ready", stopping: false);

    [Fact] void should_stay_in_rotation() => _statusCode.ShouldEqual(HttpStatusCode.OK);
    [Fact] void should_report_degraded() => _body.Split('\n')[0].ShouldEqual("Degraded");
    [Fact] void should_give_the_overload_reason_on_a_second_line() => _body.Split('\n').Length.ShouldEqual(2);
}
