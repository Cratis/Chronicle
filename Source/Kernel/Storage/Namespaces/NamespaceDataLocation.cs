// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Namespaces;

/// <summary>Resolves persisted physical namespace names and proposes names for new data generations.</summary>
public static class NamespaceDataLocation
{
    /// <summary>Resolves the physical name, preserving the original namespace name when no location was reserved.</summary>
    /// <param name="lifecycle">The lifecycle that owns the data.</param>
    /// <returns>The physical namespace name.</returns>
    public static EventStoreNamespaceName Resolve(NamespaceLifecycle lifecycle) =>
        lifecycle.StorageName is { } name ? new(name) : lifecycle.Namespace;

    /// <summary>Builds a candidate that must be checked for existing namespace claims and data before use.</summary>
    /// <param name="name">The logical namespace name.</param>
    /// <param name="generation">The proposed generation.</param>
    /// <returns>The proposed physical namespace name.</returns>
    public static EventStoreNamespaceName Candidate(EventStoreNamespaceName name, long generation) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{name.Value}~#{generation}"));
}
