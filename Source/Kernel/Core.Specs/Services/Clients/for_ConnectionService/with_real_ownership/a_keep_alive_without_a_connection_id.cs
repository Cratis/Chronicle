// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.Clients.for_ConnectionService.with_real_ownership;

public class a_keep_alive_without_a_connection_id : given.a_service_with_real_ownership
{
    Exception _result;

    async Task Because() => _result = await KeepAlive(AuthenticatedCalls.As("alice"), string.Empty);

    [Fact] void should_be_refused() => ((RpcException)_result).StatusCode.ShouldEqual(StatusCode.PermissionDenied);
    [Fact] void should_log_that_the_connection_id_is_missing() => _log.Entries.Single(_ => _.Level == LogLevel.Warning).Message.ShouldContain("missing_connection_id");
}
