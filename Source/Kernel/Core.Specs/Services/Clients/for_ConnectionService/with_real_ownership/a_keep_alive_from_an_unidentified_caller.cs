// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.Clients.for_ConnectionService.with_real_ownership;

public class a_keep_alive_from_an_unidentified_caller : given.a_service_with_real_ownership
{
    Exception _result;

    async Task Establish() => await Open(AuthenticatedCalls.As("alice"));

    async Task Because() => _result = await KeepAlive(AuthenticatedCalls.Unauthenticated());

    [Fact] void should_be_refused() => ((RpcException)_result).StatusCode.ShouldEqual(StatusCode.PermissionDenied);
    [Fact] void should_log_that_the_caller_is_unidentified() => _log.Entries.Single(_ => _.Level == LogLevel.Warning).Message.ShouldContain("unidentified_caller");
}
