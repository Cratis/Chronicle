// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Projections;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections;

/// <summary>
/// Represents event-store-scoped projection definition history in SQL.
/// </summary>
/// <param name="eventStore">The event store name.</param>
/// <param name="database">The database.</param>
public class ProjectionDefinitionHistoryStorage(EventStoreName eventStore, IDatabase database) : IProjectionDefinitionHistoryStorage
{
    /// <inheritdoc/>
    public async Task Record(ProjectionDefinitionHistoryEntry entry)
    {
        var definition = entry.Definition.ToSql();
        await using var scope = await database.EventStore(eventStore);
        if (scope.DbContext.Database.IsNpgsql())
        {
            var helper = scope.DbContext.GetService<ISqlGenerationHelper>();
            string N(string name) => helper.DelimitIdentifier(name);
            var table = N(WellKnownTableNames.ProjectionDefinitionHistory);
            var projection = N(nameof(ProjectionDefinitionHistoryRow.ProjectionId));
            var digest = N(nameof(ProjectionDefinitionHistoryRow.Digest));
            var algorithm = N(nameof(ProjectionDefinitionHistoryRow.DigestAlgorithm));
            var version = N(nameof(ProjectionDefinitionHistoryRow.RegisteringVersion));
            var recordedAt = N(nameof(ProjectionDefinitionHistoryRow.RecordedAt));
            var definitions = N(nameof(ProjectionDefinitionHistoryRow.Definitions));
            var sql = $"INSERT INTO {table} ({projection}, {digest}, {algorithm}, {version}, {recordedAt}, {definitions}) " +
                "VALUES ({0}, {1}, {2}, {3}, {4}, CAST({5} AS jsonb)) " +
                $"ON CONFLICT ({projection}, {digest}) DO NOTHING";
            try
            {
                await scope.DbContext.Database.ExecuteSqlRawAsync(
                    sql,
                    entry.Projection.Value,
                    entry.Digest.Value,
                    entry.DigestAlgorithm,
                    entry.RegisteringVersion,
                    entry.RecordedAt.ToUniversalTime(),
                    JsonSerializer.Serialize(definition.Definitions));
            }
            catch (Npgsql.PostgresException error)
            {
                // Raw SQL bypasses SaveChangesAsync. Preserve its exception contract for other database errors.
                throw new DbUpdateException("PostgreSQL rejected the projection history entry.", error);
            }

            return;
        }

        scope.DbContext.ProjectionDefinitionHistory.Add(new()
        {
            ProjectionId = entry.Projection,
            Digest = entry.Digest,
            DigestAlgorithm = entry.DigestAlgorithm,
            RegisteringVersion = entry.RegisteringVersion,
            RecordedAt = entry.RecordedAt,
            Definitions = definition.Definitions
        });
        try
        {
            await scope.DbContext.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (error.IsUniqueViolation())
        {
            // The first registration owns both the content and its metadata.
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionDefinitionHistoryEntry>> GetFor(ProjectionId projectionId)
    {
        await using var scope = await database.EventStore(eventStore);
        var rows = await scope.DbContext.ProjectionDefinitionHistory.AsNoTracking().WhereExact(scope.DbContext, _ => _.ProjectionId, projectionId, projectionId.Value).ToArrayAsync();
        return rows.Select(_ => new ProjectionDefinitionHistoryEntry(
                _.ProjectionId,
                _.Digest,
                _.DigestAlgorithm,
                _.RegisteringVersion,
                _.RecordedAt,
                new Projection { Id = _.ProjectionId, Definitions = _.Definitions }.ToKernel()))
            .OrderBy(_ => _.RecordedAt)
            .ThenBy(_ => _.Digest.Value, StringComparer.Ordinal)
            .ToArray();
    }
}
