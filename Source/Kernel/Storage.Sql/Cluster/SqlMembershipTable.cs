// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Orleans.Configuration;

namespace Cratis.Chronicle.Storage.Sql.Cluster;

/// <summary>
/// Stores Orleans membership in PostgreSQL or SQL Server with atomic cluster-version and per-silo ETag comparisons.
/// </summary>
/// <param name="database">The migration-aware cluster database.</param>
/// <param name="options">The Orleans cluster identity.</param>
public partial class SqlMembershipTable(IDatabase database, IOptions<ClusterOptions> options) : IMembershipTable
{
    readonly SqlStorageTelemetry _telemetry = SqlStorageTelemetry.For(database);
    readonly string _clusterId = options.Value.ClusterId;

    /// <inheritdoc/>
    public async Task InitializeMembershipTable(bool tryInitTableVersion)
    {
        await using var scope = await Scope();
        var context = scope.DbContext;
        RequireServerDatabase(context);
        if (tryInitTableVersion)
        {
            await context.Database.CreateExecutionStrategy().ExecuteInTransactionAsync(
                () => MembershipSql.Initialize(context, _clusterId),
                () => context.Set<MembershipVersion>().AnyAsync(row => row.ClusterId == _clusterId),
                IsolationLevel.ReadCommitted);
        }
    }

    /// <inheritdoc/>
    public async Task<MembershipTableData> ReadAll()
    {
        await using var scope = await Scope();
        return await Read(scope.DbContext, null);
    }

    /// <inheritdoc/>
    public async Task<MembershipTableData> ReadRow(SiloAddress key)
    {
        await using var scope = await Scope();
        return await Read(scope.DbContext, key);
    }

    /// <inheritdoc/>
    public Task<bool> InsertRow(MembershipEntry entry, TableVersion tableVersion) => Write(entry, null, tableVersion);

    /// <inheritdoc/>
    public Task<bool> UpdateRow(MembershipEntry entry, string etag, TableVersion tableVersion) => Write(entry, etag, tableVersion);

    /// <inheritdoc/>
    public async Task UpdateIAmAlive(MembershipEntry entry)
    {
        await using var scope = await Scope();
        RequireServerDatabase(scope.DbContext);
        var row = entry.ToSql(_clusterId, 0);
        await Rows(scope.DbContext, row).ExecuteUpdateAsync(update => update.SetProperty(member => member.IAmAliveTime, row.IAmAliveTime));
    }

    /// <inheritdoc/>
    public async Task CleanupDefunctSiloEntries(DateTimeOffset beforeDate)
    {
        await using var scope = await Scope();
        var context = scope.DbContext;
        RequireServerDatabase(context);
        var cutoff = beforeDate.UtcDateTime;
        var candidates = await context.Set<MembershipRow>().AsNoTracking()
            .Where(row => row.ClusterId == _clusterId && row.Status == (int)SiloStatus.Dead && row.IAmAliveTime < cutoff && row.StartTime < cutoff)
            .ToListAsync();
        foreach (var row in candidates.Where(row => row.ToOrleans().SuspectTimes?.Exists(vote => vote.Item2 >= cutoff) != true))
        {
            await Rows(context, row)
                .Where(member => member.Status == (int)SiloStatus.Dead && member.ETag == row.ETag && member.IAmAliveTime == row.IAmAliveTime)
                .ExecuteDeleteAsync();
        }
    }

    /// <inheritdoc/>
    public async Task DeleteMembershipTableEntries(string clusterId)
    {
        await using var scope = await Scope();
        var context = scope.DbContext;
        RequireServerDatabase(context);
        await context.Database.CreateExecutionStrategy().ExecuteInTransactionAsync(
            () => context.Set<MembershipVersion>().Where(row => row.ClusterId == clusterId).ExecuteDeleteAsync(),
            async () => !await context.Set<MembershipVersion>().AnyAsync(row => row.ClusterId == clusterId),
            IsolationLevel.ReadCommitted);
    }

    static void RequireServerDatabase(ClusterDbContext context)
    {
        if (!context.Database.IsNpgsql() && !context.Database.IsSqlServer())
        {
            throw new SqlMembershipRequiresServerDatabase(context.Database.ProviderName);
        }
    }

    static IQueryable<MembershipRow> Rows(ClusterDbContext context, MembershipRow row) => context.Set<MembershipRow>()
        .Where(member => member.ClusterId == row.ClusterId && member.Address == row.Address && member.Port == row.Port && member.Generation == row.Generation);

    async Task<MembershipTableData> Read(ClusterDbContext context, SiloAddress? address)
    {
        RequireServerDatabase(context);

        // One attempt: Orleans retries membership reads itself (join for MaxJoinAttemptTime,
        // periodic refresh with backoff); an inner retry would stall failure detection.
        await context.Database.OpenConnectionAsync();

        // The version MUST precede the rows: a concurrent writer then invalidates this view's CAS.
        var version = await context.Set<MembershipVersion>().AsNoTracking().SingleOrDefaultAsync(row => row.ClusterId == _clusterId);
        if (version is null)
        {
            return new MembershipTableData(new TableVersion(0, "0"));
        }

        var query = context.Set<MembershipRow>().AsNoTracking().Where(row => row.ClusterId == _clusterId);
        if (address is not null)
        {
            var ip = address.Endpoint.Address.ToString();
            query = query.Where(row => row.Address == ip && row.Port == address.Endpoint.Port && row.Generation == address.Generation);
        }

        var rows = await query.ToListAsync();
        var members = rows.ConvertAll(row => Tuple.Create(row.ToOrleans(), row.ETag.ToString(CultureInfo.InvariantCulture)));
        return new MembershipTableData(members, new TableVersion(version.Version, version.Version.ToString(CultureInfo.InvariantCulture)));
    }

    // Scope ownership transfers to the caller, which disposes it.
#pragma warning disable CA2000
    Task<DbContextScope<ClusterDbContext>> Scope() => database is Database sql ? sql.ClusterForMembership() : database.Cluster();
#pragma warning restore CA2000
}
