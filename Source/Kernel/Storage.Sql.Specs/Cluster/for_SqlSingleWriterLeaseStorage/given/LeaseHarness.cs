// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Sql.Cluster.for_SqlMembershipTable.given;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_SqlSingleWriterLeaseStorage.given;

public sealed class LeaseHarness(MembershipHarness? server = null) : IAsyncDisposable
{
    readonly ReadCounter _reads = new();
    SqliteConnection? _anchor;

    public int ReadCount => _reads.Count;

    public async Task Initialize()
    {
        if (server is not null)
        {
            await server.Initialize(false);
            return;
        }

        _anchor = new SqliteConnection($"Data Source=lease_{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        await _anchor.OpenAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public ClusterDbContext CreateContext() => server?.CreateContext(_reads) ?? new ClusterDbContext(
        new DbContextOptionsBuilder<ClusterDbContext>().UseSqlite(_anchor!.ConnectionString).AddConceptAsSupport().IgnoringManyServiceProviders().AddInterceptors(_reads).Options);

    public async Task Expire()
    {
        await using var context = CreateContext();
        await context.Set<SingleWriterLeaseRow>().ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ExpiresAt, DateTime.UnixEpoch));
    }

    public async ValueTask DisposeAsync()
    {
        if (server is not null) await server.DisposeAsync();
        if (_anchor is not null) await _anchor.DisposeAsync();
    }

    sealed class ReadCounter : DbCommandInterceptor
    {
        int _count;

        public int Count => Volatile.Read(ref _count);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _count);
            return ValueTask.FromResult(result);
        }
    }
}
