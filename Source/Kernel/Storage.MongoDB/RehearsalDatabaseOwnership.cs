// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.Namespaces;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>Checks ownership of built-in MongoDB database placements before a rehearsal can be discarded.</summary>
internal static class RehearsalDatabaseOwnership
{
    /// <summary>Verifies that no other Chronicle storage identity owns the rehearsal database.</summary>
    /// <param name="database">The MongoDB database.</param>
    /// <param name="options">The Chronicle options.</param>
    /// <param name="stores">The known event stores.</param>
    /// <param name="eventStore">The event store of the rehearsal.</param>
    /// <param name="namespace">The rehearsal namespace.</param>
    /// <param name="databaseName">The physical database name to verify.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidOperationException">Thrown when ownership cannot be verified or the database is shared.</exception>
    internal static async Task Verify(
        IDatabase database,
        ChronicleOptions options,
        IEnumerable<EventStoreName> stores,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        string? databaseName)
    {
        var settings = options.Storage;
        if (settings.ConnectionResolution.IsConfigured || options.Sinks.Configurations.Count != 0 || databaseName is null)
        {
            throw new InvalidOperationException("Exclusive rehearsal database ownership cannot be verified with custom connection resolution or named sinks.");
        }

        var production = Concepts.Branches.BranchScope.NamespaceOf(@namespace);
        var readModels = ReadModelDatabaseName(settings, eventStore, production);
        var cluster = database.GetCollection<EventStore>(WellKnownCollectionNames.EventStores).Database.DatabaseNamespace.DatabaseName;
        RefuseDatabaseCollision(cluster, databaseName, readModels);
        foreach (var store in stores.Append(eventStore).Append(EventStoreName.System).Distinct())
        {
            RefuseDatabaseCollision(DatabaseNames.ForEventStore(store, settings.DatabaseNamePrefix, settings.SystemDatabaseName), databaseName, readModels);
            var listing = database.GetEventStoreDatabase(store).GetCollection<MongoDBNamespace>(WellKnownCollectionNames.Namespaces);
            var names = (await listing.Find(_ => true).ToListAsync()).Select(entry => (EventStoreNamespaceName)entry.Name);
            foreach (var name in names.Append(EventStoreNamespaceName.Default).Distinct())
            {
                var owner = Concepts.Branches.BranchScope.EventStoreNamespaceOf(name);
                if (store != eventStore || owner != @namespace)
                {
                    RefuseDatabaseCollision(DatabaseNames.ForEventStoreNamespace(store, owner, settings.DatabaseNamePrefix, settings.SystemDatabaseName), databaseName, readModels);
                }

                // The raw listing covers legacy names; the base name covers default rehearsal and branch sinks.
                var root = Concepts.Branches.BranchScope.NamespaceOf(name);
                CheckReadModelOwner(settings, eventStore, production, store, name, databaseName, readModels);
                if (root != name)
                {
                    CheckReadModelOwner(settings, eventStore, production, store, root, databaseName, readModels);
                }
            }
        }
    }

    static void CheckReadModelOwner(
        Configuration.Storage settings,
        EventStoreName eventStore,
        EventStoreNamespaceName production,
        EventStoreName store,
        EventStoreNamespaceName owner,
        string databaseName,
        string? readModels) =>
        RefuseDatabaseCollision(ReadModelDatabaseName(settings, store, owner), databaseName, store == eventStore && owner == production ? null : readModels);

    static string? ReadModelDatabaseName(Configuration.Storage settings, EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        // The built-in provider refuses a read model database for this reserved namespace.
        if (@namespace.Value.Equals("es", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return DatabaseNames.ForReadModels(eventStore, @namespace, settings.DatabaseNamePrefix, settings.SystemDatabaseName);
    }

    static void RefuseDatabaseCollision(string? owner, string databaseName, string? readModels)
    {
        if (owner is not null && (string.Equals(owner, databaseName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(owner, readModels, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Database '{owner}' targeted by rehearsal discard also belongs to another Chronicle storage identity.");
        }
    }
}
