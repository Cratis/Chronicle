---
title: Manage Cratis Chronicle namespaces
uid: Chronicle.Namespaces
description: Use Cratis Chronicle namespaces to separate tenant data within one event store, choose namespace resolution, and remove a namespace when retiring a tenant.
---

Cratis Chronicle namespaces separate tenant data within a single event store. Each namespace has its own events, observer progress, and read models while sharing the Chronicle deployment. Use one namespace per tenant when tenants share an application but need separate data; choose how the client selects that namespace before handling tenant operations.

A namespace can also separate environments or business domains that share an event store. This is data separation, not a separate deployment or an authorization policy.

If you do not specify a namespace or configure a resolver that selects another one, the .NET client uses `EventStoreNamespaceName.Default`. A resolved event store remains bound to its namespace; changing tenant context does not retarget an instance you already obtained.

For database naming and the effect on read-model queries, see [Namespaces and data isolation](../concepts/namespaces.md).

## Namespaces and tenancy

The cross-product [Organization, workspace and namespace](https://cratis.io/concepts/organization-workspace-namespace/) explanation distinguishes the vocabulary from each product's operational mapping. Here, a namespace segregates data within one event store; it does not establish identity or membership, and products need not share one tenant or namespace identifier.

Map an authorized tenant id to a namespace so the event store instance operates on that tenant's data. Namespace selection does not check whether the caller may access that tenant. Your application must validate tenant access and decide whether a missing tenant may use the default namespace.

The Cratis Arc Chronicle integration registers a resolver that maps Arc's current tenant to a namespace. You do not need a second resolver for the same tenant context. See [Arc Chronicle tenancy](/arc/backend/csharp/chronicle/tenancy/) for the mapping and its default-tenant behavior.

For the full path from selecting a tenant to deciding which database stores its data, continue with [Tenancy](../tenancy/index.md).

## Removing a namespace

When retiring a tenant, stop requests and background clients that use its namespace before calling `RemoveNamespace` with its name on the event store (`IEventStore.RemoveNamespace` in the .NET client). Otherwise, continued use can create the namespace again. The default namespace cannot be removed.

**Do not remove namespaces during a rolling upgrade.** Upgrade every silo and namespace administration endpoint first. Older silos may not honor the closed name. See [Upgrade before removing namespaces](incarnation-fence.md#upgrade-before-removing-namespaces).

On storage that keeps a namespace lifecycle, removal closes the name before deleting data. While it runs, Chronicle hides the name from namespace listings and refuses requests to use it. Do not retry a writer by recreating the name. Wait for removal to finish, and only reuse the name if you intend to start a new incarnation. A writer bound to the old incarnation must not replay an old decision into the replacement.

To make sure you remove the lifetime you mean to, call `RemoveNamespaceIncarnation` with the incarnation you captured (`IEventStore.RemoveNamespaceIncarnation` in the .NET client). A different current incarnation refuses the removal and changes nothing; removing an incarnation that is already removed succeeds. `RemoveNamespace` removes whatever incarnation is current. A kernel without the rpc answers `UNIMPLEMENTED`, which means pinned removal is not supported. See [Remove a pinned incarnation](incarnation-fence.md#remove-a-pinned-incarnation).

Chronicle clears the namespace registration and removes observers and their reminders. It waits for reactions to earlier namespace additions to finish, then asks the namespace's grains (server-side workers) to stop and waits for their final writes before dropping data. If data still exists after the drop, Chronicle checks for active workers and repeats the drop before marking the namespace Removed.

If removal is interrupted, Chronicle can repeat safe steps for the same incarnation. If it cannot continue safely or runs out of retries, the name stays closed. Inspect the [namespace recovery status](../operations/recover-a-namespace.md) before taking action. Closing and RecoveryRequired are not successful deletion.

Chronicle drops the database containing the namespace's events, observer state, and indexes on MongoDB, PostgreSQL, and SQL Server. On SQLite it deletes the namespace database file and its sidecar files. Recreating a namespace whose database was dropped starts with an empty event sequence. Namespace removal does not drop application-owned read models written by projections and reducers.

SQL providers drop a namespace database or file only if Chronicle placed it and recorded that it created it. Chronicle retains the data and logs a warning if a connection resolver supplied the placement, if Chronicle adopted an existing database, or if the database predates creation tracking. Arrange cleanup with the database owner before reusing the namespace if you need an empty sequence.

The PostgreSQL maintenance connection must connect to `postgres` as the database owner or a superuser, with permission to close remaining sessions. The SQL Server maintenance connection uses `master` and needs permission to drop the database. Outside Azure SQL Database it also needs permission to see and terminate sessions on the target database. SQLite requires permission to remove the files. If the drop fails, Chronicle keeps the namespace closed for recovery.

### Encryption keys after a removal

Chronicle deletes a namespace's encryption keys only by dropping the storage that holds them. The keys stay in a SQL database that Chronicle retains, and in a separately registered external key store. If you use the name again, the new namespace gets the same keys for the same subjects. Delete those keys yourself if they must not be used again.

### Reusing a name after an upgrade

A server keeps encryption keys in memory. From 19.278.2, every active server clears a removed namespace's keys before the name can be used again. If a server does not confirm in time, the namespace is not created and the error says to try again.

**Upgrade every server to 19.278.2 or later before you reuse a removed namespace's name.** An older server confirms without clearing its keys, and nothing shows that it still has them. On storage without namespace lifecycles, the keys are cleared only when the namespace is removed. There, restart any server that could not be reached during the removal before you reuse the name.

If a name was reused while an older server was running, that server may have encrypted new values with a key that exists only in its memory. Recover them before you restart or upgrade it:

1. Find the servers that have been running since before the namespace was removed. Only values written after the reuse, by one of those servers, can be affected.
2. Connect a client directly to one of these servers, not through a load balancer. Read the events that were written after the reuse, and save their values outside Chronicle. Do the same for values in read models that Chronicle writes, because they can be encrypted with the same key. Repeat for each server.
3. Upgrade the servers. A value that was not saved can no longer be read.
4. Append the saved values again as new events. The values in the original events stay unreadable.

Reading through a server that does not have the key fails or returns an empty value. **An empty value here does not mean that the subject was erased.** A server can also have dropped the key from memory already, and then the value is lost.

## Topics

- [Namespace incarnation fence](incarnation-fence.md): bind decisions to a namespace lifetime and handle removal/recreation safely.
- [DotNET client usage](dotnet-client): select a namespace in a direct client or worker service.
- [ASP.NET Core namespace resolution](aspnetcore): select a namespace from an HTTP request and enforce tenant access.

