// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

public sealed class an_intercepted_open(Func<int, CancellationToken, ValueTask<InterceptionResult>> open) : DbConnectionInterceptor
{
    public an_intercepted_open(Func<int, InterceptionResult> open)
        : this((attempt, _) => ValueTask.FromResult(open(attempt)))
    {
    }

    public int Attempts { get; private set; }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default) =>
        open(++Attempts, cancellationToken);
}
