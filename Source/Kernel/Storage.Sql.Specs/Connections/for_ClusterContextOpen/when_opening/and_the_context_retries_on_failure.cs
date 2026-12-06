// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.given;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.when_opening;

public class and_the_context_retries_on_failure : Specification
{
    readonly an_open_interceptor _interceptor = new(_ => InterceptionResult.Suppress());

    Task Because() => _interceptor.WithContext((context, token) => ClusterContextOpen.Open(context, SqlConnectionOpenRetry.Budget, cancellationToken: token), retryOnFailure: true);

    [Fact] void should_leave_opening_to_the_contexts_execution_strategy() => _interceptor.Attempts.ShouldEqual(0);
}
