// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.given;

internal sealed class an_open_interceptor(Func<int, InterceptionResult> open) : DbConnectionInterceptor
{
    public int Attempts { get; private set; }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(open(++Attempts));

    public async Task WithContext(Func<ClusterDbContext, CancellationToken, Task> action, bool retryOnFailure = false)
    {
        // A watchdog only: retry delays are driven by the spec's manual clock.
        using var watchdog = new CancellationTokenSource(TimeSpan.FromSeconds(15), TimeProvider.System);
        await using var context = CreateContext(retryOnFailure);
        await action(context, watchdog.Token);
    }

    ClusterDbContext CreateContext(bool retryOnFailure)
    {
        var options = new DbContextOptionsBuilder<ClusterDbContext>()
            .UseSqlServer("Server=unused;Database=chronicle", sql =>
            {
                if (retryOnFailure)
                {
                    sql.EnableRetryOnFailure();
                }
            })
            .AddConceptAsSupport()
            .AddInterceptors(this)
            .WithoutServiceProviderCaching()
            .Options;
        return new ClusterDbContext(options);
    }
}
