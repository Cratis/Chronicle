// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Projections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjectionDefinitionsStorage"/> for SQL.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage.</param>
public class ProjectionDefinitionsStorage(EventStoreName eventStore, IDatabase database) : IProjectionDefinitionsStorage
{
    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionDefinition>> GetAll()
    {
        await using var scope = await database.EventStore(eventStore);
        var projections = await scope.DbContext.Projections.ToListAsync();
        return projections.Select(projection => projection.ToKernel()).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionDefinition>> GetProducersFor(ReadModelIdentifier readModel, ProjectionId? namedProjection)
    {
        await using var scope = await database.EventStore(eventStore);
        var projections = await scope.DbContext.Projections
            .Where(projection => projection.ReadModelName == readModel.Value || projection.Id == namedProjection)
            .ToListAsync();
        return projections.Select(projection => projection.ToKernel()).ToArray();
    }

    /// <inheritdoc/>
    public async Task<bool> Has(ProjectionId id)
    {
        await using var scope = await database.EventStore(eventStore);
        return await scope.DbContext.Projections.AnyAsync(projection => projection.Id == id);
    }

    /// <inheritdoc/>
    public async Task<ProjectionDefinition> Get(ProjectionId id)
    {
        await using var scope = await database.EventStore(eventStore);
        var entity = await scope.DbContext.Projections
            .Where(p => p.Id == id)
            .FirstOrDefaultAsync();

        return entity?.ToKernel()!;
    }

    /// <inheritdoc/>
    public async Task<ProjectionDefinition?> FindOrDefault(ProjectionId id)
    {
        // The caller gives up after its own budget; cancelling here keeps the query from outliving that wait.
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await using var scope = await database.EventStore(eventStore);
        var entity = await scope.DbContext.Projections
            .Where(p => p.Id == id)
            .FirstOrDefaultAsync(budget.Token);

        return entity?.ToKernel();
    }

    /// <inheritdoc/>
    public async Task Delete(ProjectionId id)
    {
        await using var scope = await database.EventStore(eventStore);
        var entity = await scope.DbContext.Projections.FindAsync(id);
        if (entity != null)
        {
            scope.DbContext.Projections.Remove(entity);
            await scope.DbContext.SaveChangesAsync();
        }
    }

    /// <inheritdoc/>
    public async Task DeleteWithRegistrant(ProjectionId id)
    {
        await using var scope = await database.EventStore(eventStore);
        var registrant = await scope.DbContext.ProjectionRegistrants.FindAsync(id);
        if (registrant != null)
        {
            scope.DbContext.ProjectionRegistrants.Remove(registrant);
        }

        var projection = await scope.DbContext.Projections.FindAsync(id);
        if (projection != null)
        {
            scope.DbContext.Projections.Remove(projection);
        }

        if (registrant != null || projection != null)
        {
            await scope.DbContext.SaveChangesAsync();
        }
    }

    /// <inheritdoc/>
    public async Task Save(ProjectionDefinition definition)
    {
        await using var scope = await database.EventStore(eventStore);
        var entity = definition.ToSql();
        await scope.DbContext.Projections.Upsert(entity);
    }

    /// <inheritdoc/>
    public async Task<bool> TrySetVersion(ProjectionId id, string? expectedVersion, string? version)
    {
        await using var scope = await database.EventStore(eventStore);
        var context = scope.DbContext.Database;
        return await context.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await context.BeginTransactionAsync();
            var original = await ReadDefinitions(context, id.Value);
            if (original is null) return false;

            var generations = JsonNode.Parse(original)!.AsObject();
            var key = ProjectionGeneration.First.ToString();
            if (generations[key] is not { } generation) return false;

            var definition = JsonNode.Parse(generation.GetValue<string>())!.AsObject();
            var storedVersion = VersionOf(definition);
            if (storedVersion == version) return true;
            if (storedVersion != expectedVersion) return false;

            generations[key] = WithVersion(definition, version);
            var updated = await UpdateVersion(context, id.Value, original, generations.ToJsonString());

            // A peer that wrote between the read and the update may have set exactly this version, which is still a success.
            var applied = updated == 1 || await HasVersion(context, id.Value, version);
            await transaction.CommitAsync();
            return applied;
        });
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ProjectionId, string>> GetRegistrants()
    {
        await using var scope = await database.EventStore(eventStore);
        var rows = await scope.DbContext.ProjectionRegistrants.ToListAsync();
        return rows.ToDictionary(row => row.Id, row => row.Registrant);
    }

    /// <inheritdoc/>
    public async Task SetRegistrants(IReadOnlyDictionary<ProjectionId, string> registrants)
    {
        if (registrants.Count == 0) return;

        await using var scope = await database.EventStore(eventStore);
        foreach (var (id, registrant) in registrants)
        {
            await scope.DbContext.ProjectionRegistrants.Upsert(new ProjectionRegistrantRow { Id = id, Registrant = registrant });
        }
    }

    /// <inheritdoc/>
    public async Task ClearRegistrants()
    {
        await using var scope = await database.EventStore(eventStore);
        await scope.DbContext.ProjectionRegistrants.ExecuteDeleteAsync();
    }

    static Task<string?> ReadDefinitions(DatabaseFacade context, string id) =>
        context.SqlQueryRaw<string>(
            context.IsSqlServer()
                ? "SELECT [Definitions] AS [Value] FROM [Projections] WHERE [Id] = {0}"
                : """SELECT CAST("Definitions" AS text) AS "Value" FROM "Projections" WHERE "Id" = {0}""",
            id).SingleOrDefaultAsync();

    static async Task<bool> HasVersion(DatabaseFacade context, string id, string? version) =>
        await ReadDefinitions(context, id) is { } stored &&
        JsonNode.Parse(stored)![ProjectionGeneration.First.ToString()] is { } generation &&
        VersionOf(JsonNode.Parse(generation.GetValue<string>())!.AsObject()) == version;

    static string? VersionOf(JsonObject definition) => (definition["PinnedDefinition"] ?? definition)["Version"]?.GetValue<string>();

    static string WithVersion(JsonObject definition, string? version)
    {
        definition["Version"] = version;
        if (definition["PinnedDefinition"] is { } pinned)
        {
            // Pinned definitions also carry the version in the exact-generation representation.
            pinned["Version"] = version;
        }

        return definition.ToJsonString();
    }

    static Task<int> UpdateVersion(DatabaseFacade context, string id, string original, string updated)
    {
        // Match the entire version-bearing payload exactly, so a peer's version OR definition change prevents this update.
        var sql = context switch
        {
            var database when database.IsSqlServer() => "UPDATE [Projections] SET [Definitions] = {0} WHERE [Id] = {1} " +
                "AND [Definitions] COLLATE Latin1_General_100_BIN2 = {2} AND DATALENGTH([Definitions]) = DATALENGTH(CAST({2} AS nvarchar(max)))",
            var database when database.IsNpgsql() => """UPDATE "Projections" SET "Definitions" = CAST({0} AS jsonb) WHERE "Id" = {1} """ +
                """AND CAST("Definitions" AS text) COLLATE "C" = {2}""",
            _ => """UPDATE "Projections" SET "Definitions" = {0} WHERE "Id" = {1} AND "Definitions" COLLATE BINARY = {2}"""
        };
        return context.ExecuteSqlAsync(FormattableStringFactory.Create(sql, updated, id, original));
    }
}
