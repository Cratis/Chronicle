// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the key of the <see cref="IBranchCatalog"/> of a namespace.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/>.</param>
public record BranchCatalogKey(EventStoreName EventStore, EventStoreNamespaceName Namespace)
{
    /// <summary>
    /// Implicitly convert from a string to <see cref="BranchCatalogKey"/>.
    /// </summary>
    /// <param name="key">The string to convert from.</param>
    public static implicit operator BranchCatalogKey(string key) => Parse(key);

    /// <summary>
    /// Implicitly convert from <see cref="BranchCatalogKey"/> to a string.
    /// </summary>
    /// <param name="key">The <see cref="BranchCatalogKey"/> to convert from.</param>
    public static implicit operator string(BranchCatalogKey key) => key.ToString();

    /// <summary>
    /// Parse a key from its string form.
    /// </summary>
    /// <param name="key">The string form.</param>
    /// <returns>The <see cref="BranchCatalogKey"/>.</returns>
    public static BranchCatalogKey Parse(string key) => KeyHelper.Parse<BranchCatalogKey>(key);

    /// <inheritdoc/>
    public override string ToString() => KeyHelper.Combine(EventStore, Namespace);
}
