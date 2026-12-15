// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Namespaces;

/// <summary>Resolves persisted physical namespace names and proposes names for new data generations.</summary>
public static class NamespaceDataLocation
{
    /// <summary>Resolves the physical name, preserving the original namespace name when no location was reserved.</summary>
    /// <param name="lifecycle">The lifecycle that owns the data.</param>
    /// <returns>The physical namespace name.</returns>
    public static EventStoreNamespaceName Resolve(NamespaceLifecycle lifecycle) =>
        lifecycle.StorageName is { } name ? new(name) : lifecycle.Namespace;

    /// <summary>Resolves a scope relative to a separately located base, or leaves its legacy name unchanged.</summary>
    /// <param name="scope">The logical scope.</param>
    /// <param name="origin">The base namespace lifecycle.</param>
    /// <returns>The resolved scope location, or null to keep its legacy name.</returns>
    public static string? ResolveScope(BranchScope scope, NamespaceLifecycle? origin) => origin?.StorageName is null
        ? null
        : ResolveScope(scope, Resolve(origin));

    /// <summary>Appends the canonical logical scope suffix to a physical base.</summary>
    /// <param name="scope">The logical scope.</param>
    /// <param name="physicalBase">The physical location of its base namespace.</param>
    /// <returns>The physical scope name.</returns>
    public static string ResolveScope(BranchScope scope, EventStoreNamespaceName physicalBase) =>
        (scope with { Namespace = physicalBase }).ScopedNamespace.Value;

    /// <summary>Builds a candidate that must be checked for existing namespace claims and data before use.</summary>
    /// <param name="name">The logical namespace name.</param>
    /// <param name="generation">The proposed generation.</param>
    /// <returns>The proposed physical namespace name.</returns>
    public static EventStoreNamespaceName Candidate(EventStoreNamespaceName name, long generation) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{name.Value}~#{generation}"));
}
