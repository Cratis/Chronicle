// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Storage.Sql.Cluster;

/// <summary>
/// Identifies one immutable logical database binding.
/// </summary>
/// <param name="Kind">The owning schema.</param>
/// <param name="EventStore">The store name.</param>
/// <param name="Namespace">The explicit namespace, including Default.</param>
internal sealed record DatabaseIdentity(DatabaseKind Kind, string EventStore, string Namespace)
{
    /// <summary>
    /// Gets the namespace whose databases the identity names.
    /// </summary>
    /// <remarks>
    /// A rehearsal has an event store database of its own, named like a namespace '{namespace}~{rehearsal}'. A branch has
    /// none: its tables live in its origin's event store database - the namespace's for a branch of main, the rehearsal's
    /// for a branch of a rehearsal - named with its suffix (<see cref="Branches.TableSuffixes"/>). The read models of both
    /// live in the namespace's read model database.
    /// </remarks>
    public string Namespace { get; init; } = Kind switch
    {
        DatabaseKind.Namespace => Concepts.Branches.BranchScope.EventStoreNamespaceOf(Namespace).Value,
        DatabaseKind.ReadModels => Concepts.Branches.BranchScope.NamespaceOf(Namespace).Value,
        _ => Namespace
    };

    /// <summary>Gets the namespace segment of the reserved location, or null for legacy naming.</summary>
    public string? StorageName { get; init; }

    /// <summary>Gets the namespace component of the durable binding and creation-proof key.</summary>
    public string BindingNamespace => Kind == DatabaseKind.Namespace ? StorageName ?? Namespace : Namespace;

    /// <summary>
    /// Gets the reserved cluster identity.
    /// </summary>
    internal static DatabaseIdentity Cluster { get; } = new(DatabaseKind.Cluster, string.Empty, EventStoreNamespaceName.Default.Value);

    /// <summary>
    /// Creates a store identity.
    /// </summary>
    /// <param name="store">The event store.</param>
    /// <returns>The identity.</returns>
    internal static DatabaseIdentity Store(string store) => new(DatabaseKind.EventStore, store, EventStoreNamespaceName.Default.Value);

    /// <summary>Names the event database for a logical namespace or scope and optional physical location.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="name">The logical namespace or scope.</param>
    /// <param name="storageName">The resolved or pinned physical location, including the canonical scope suffix.</param>
    /// <returns>The database identity, with branch tables addressed in their origin database.</returns>
    internal static DatabaseIdentity ForNamespace(EventStoreName store, EventStoreNamespaceName name, string? storageName = null)
    {
        var identity = new DatabaseIdentity(DatabaseKind.Namespace, store.Value, name.Value);
        if (storageName is not null && BranchScope.TryParse(name, out var scope) && scope.IsBranch)
        {
            var suffixLength = scope.ScopedNamespace.Value.Length - scope.EventStoreNamespace.Value.Length;
            storageName = storageName[..^suffixLength];
        }
        return identity with { StorageName = storageName };
    }

    /// <summary>Names the namespace database pinned by a removal checkpoint.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="checkpoint">The checkpoint retaining the physical location.</param>
    /// <returns>The pinned database identity.</returns>
    internal static DatabaseIdentity ForNamespace(EventStoreName store, NamespaceLifecycle checkpoint) =>
        ForNamespace(store, checkpoint.Namespace, checkpoint.StorageName);

    /// <summary>
    /// Get the suffix a rehearsal's own event store database adds to the name of the namespace's, kept whole when the name
    /// has to be shortened.
    /// </summary>
    /// <returns>The rehearsal's <see cref="Concepts.Branches.BranchSuffix"/>; <see cref="Concepts.Branches.BranchSuffix.None"/> for every other database.</returns>
    internal Concepts.Branches.BranchSuffix RehearsalSuffix() =>
        Kind == DatabaseKind.Namespace && Concepts.Branches.BranchScope.TryParse(Namespace, out var scope) && scope.IsRehearsal
            ? scope.Suffix
            : Concepts.Branches.BranchSuffix.None;

    /// <summary>
    /// Get the identity of the database the rehearsal's own event store database is named after: the namespace's.
    /// </summary>
    /// <returns>The <see cref="DatabaseIdentity"/> of the namespace's database; the identity itself when it is not scoped.</returns>
    internal DatabaseIdentity WithoutRehearsal() => BranchScope.TryParse(Namespace, out var scope)
        ? this with { Namespace = scope.Namespace.Value, StorageName = StorageName?[..^(scope.Suffix.Value.Length + 1)] }
        : this;

    /// <summary>
    /// Builds the original, unclipped database name.
    /// </summary>
    /// <param name="cluster">The configured cluster database.</param>
    /// <returns>The logical name.</returns>
    internal string LogicalName(string cluster) => Kind switch
    {
        DatabaseKind.Cluster => cluster,
        DatabaseKind.EventStore => $"{cluster}+es+{EventStore}",
        DatabaseKind.Namespace => $"{cluster}+es+{EventStore}+{BindingNamespace}",
        _ => Namespace == EventStoreNamespaceName.Default.Value ? $"{cluster}+{EventStore}" : $"{cluster}+{EventStore}+{Namespace}"
    };

    /// <summary>
    /// Tests the explicit ownership order for identities in the same store.
    /// </summary>
    /// <param name="other">The competing claimant.</param>
    /// <returns>Whether this identity takes precedence.</returns>
    internal bool Outranks(DatabaseIdentity other) =>
        EventStore == other.EventStore &&
        ((Kind == DatabaseKind.EventStore && other.Kind is DatabaseKind.Namespace or DatabaseKind.ReadModels) ||
         (Kind == DatabaseKind.ReadModels && other.Kind == DatabaseKind.ReadModels && Namespace == EventStoreNamespaceName.Default.Value && Namespace != other.Namespace));
}
