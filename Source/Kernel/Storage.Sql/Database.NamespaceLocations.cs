// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.EventStores;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;

namespace Cratis.Chronicle.Storage.Sql;

/// <content>Resolves the current namespace location without provisioning a database to check its lifecycle.</content>
public partial class Database
{
    /// <summary>Gets the namespace database identity used for a current operation.</summary>
    /// <param name="store">The logical event store.</param>
    /// <param name="name">The logical namespace or scope.</param>
    /// <returns>The resolved namespace identity.</returns>
    internal async Task<DatabaseIdentity> CurrentNamespaceIdentity(EventStoreName store, EventStoreNamespaceName name)
    {
        if (!options.Value.Features.SeparateRecreatedNamespaceData) return DatabaseIdentity.ForNamespace(store, name);

        var scope = BranchScope.TryParse(name, out var parsed) ? parsed : null;
        var origin = await ReadNamespaceLifecycle(store, scope?.Namespace ?? name);
        return DatabaseIdentity.ForNamespace(store, name, scope is null ? origin?.StorageName : NamespaceDataLocation.ResolveScope(scope, origin));
    }

    async Task<NamespaceLifecycle?> ReadNamespaceLifecycle(EventStoreName store, EventStoreNamespaceName name)
    {
        var target = await ExistingTarget(DatabaseIdentity.Store(store.Value), ConnectionPurpose.Runtime);
        if (target is null) return null;
        try
        {
            await using var context = new EventStoreDbContext(ReadOptions<EventStoreDbContext>(target));
            return await NamespaceLifecycleStorage.Read(context, name);
        }
        catch (Exception exception) when (IsMissingStorage(exception) || IsMissingSqliteProof(exception))
        {
            return null;
        }
    }
}
