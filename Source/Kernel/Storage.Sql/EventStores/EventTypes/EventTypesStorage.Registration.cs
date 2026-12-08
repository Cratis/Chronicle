// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes;

public partial class EventTypesStorage
{
    static void EnsureSchemaChangesStillApply(EventType? observed, EventType? current, Dictionary<uint, string> changes)
    {
        foreach (var change in changes)
        {
            var previous = SchemaFor(observed, change.Key);
            var latest = SchemaFor(current, change.Key);
            if (latest != previous && latest != change.Value)
            {
                throw new DbUpdateConcurrencyException($"Generation '{change.Key}' changed during event type registration.");
            }
        }
    }

    static string? SchemaFor(EventType? type, uint generation) =>
        type is not null && type.Schemas.TryGetValue(generation, out var schema) ? schema : null;

    static Task<bool> TrySaveRegistration(EventStoreDbContext context, EventType? observed, EventType registration, bool preserveVisibility = false) =>
        observed is null
            ? TryInsertRegistration(context, registration)
            : TryUpdateRegistration(context, observed, registration, preserveVisibility);

    static async Task<bool> TryInsertRegistration(EventStoreDbContext context, EventType registration)
    {
        context.EventTypes.Add(registration);
        try
        {
            await context.SaveChangesAsync();
            return true;
        }
        catch (Exception error) when (StorageWriteConflicts.IsUnique(error))
        {
            // Only an exact re-read can allow a retry to update. A collation-only key conflict must never update another row.
            context.Entry(registration).State = EntityState.Detached;
            return false;
        }
    }

    static async Task<bool> TryUpdateRegistration(EventStoreDbContext context, EventType observed, EventType registration, bool preserveVisibility)
    {
        var expectedSchemas = observed.Schemas;
        var expectedMigrations = observed.MigrationsJson;
        return await context.EventTypes
            .WhereExact(context, _ => _.Id, registration.Id)
            .Where(_ => _.Schemas == expectedSchemas && _.MigrationsJson == expectedMigrations)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(_ => _.Owner, registration.Owner)
                .SetProperty(_ => _.Source, registration.Source)
                .SetProperty(_ => _.Visibility, _ => preserveVisibility ? _.Visibility : registration.Visibility)
                .SetProperty(_ => _.Origin, registration.Origin)
                .SetProperty(_ => _.Tombstone, registration.Tombstone)
                .SetProperty(_ => _.Schemas, registration.Schemas)
                .SetProperty(_ => _.MigrationsJson, registration.MigrationsJson)) > 0;
    }

    async Task<IEnumerable<EventTypeId>> RegisterBatchEntry(EventStoreDbContext context, EventTypeToRegister registration)
    {
        var id = registration.Definition.Id;
        var existing = await context.EventTypes.AsNoTracking().WhereExact(context, _ => _.Id, id).FirstOrDefaultAsync();
        var candidate = PrepareBatchEntry(existing, registration);
        if (candidate is null)
        {
            return [];
        }

        // Retry only the schemas this registration changed, not every generation in its definition.
        await SaveRegistration(context, existing, candidate, registration);
        return [id];
    }

    async Task SaveRegistration(EventStoreDbContext context, EventType? observed, EventType registration, EventTypeToRegister? fullDefinition = null)
    {
        // Only the generations changed by this registration may be reapplied after a conflict.
        // An unchanged incoming generation must not undo another replica's schema evolution.
        var changes = registration.Schemas
            .Where(_ => observed is null || !observed.Schemas.TryGetValue(_.Key, out var stored) || stored != _.Value)
            .ToDictionary();
        var migrationsChanged = observed?.MigrationsJson != registration.MigrationsJson;
        var preserveVisibility = fullDefinition?.Visibility == EventTypeVisibility.Unspecified;

        // Updates preserve visibility atomically; a new row uses the caller's visibility.
        registration.Visibility = fullDefinition?.Visibility ?? registration.Visibility;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            registration.Schemas = MergeSchemas(observed?.Schemas ?? new Dictionary<uint, string>(), changes);
            if (!migrationsChanged && observed is not null)
            {
                registration.MigrationsJson = observed.MigrationsJson;
            }

            if (await TrySaveRegistration(context, observed, registration, preserveVisibility))
            {
                return;
            }

            var current = await context.EventTypes.AsNoTracking().WhereExact(context, _ => _.Id, registration.Id).FirstOrDefaultAsync();
            EnsureSchemaChangesStillApply(observed, current, changes);
            if (fullDefinition is not null)
            {
                registration.MigrationsJson = PrepareMigrations(current, fullDefinition.Definition.Migrations);
            }

            observed = current;
        }

        throw new DbUpdateConcurrencyException($"Could not register event type '{registration.Id}' after concurrent schema changes.");
    }
}
