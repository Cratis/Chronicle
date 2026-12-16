// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Compares <see cref="EdgeKey"/> values with <see cref="GraphKeyComparer"/>.
/// </summary>
internal sealed class EdgeKeyComparer : IEqualityComparer<EdgeKey>
{
    /// <summary>
    /// Gets the instance.
    /// </summary>
    public static readonly EdgeKeyComparer Instance = new();

    /// <inheritdoc/>
    public bool Equals(EdgeKey x, EdgeKey y) =>
        string.Equals(x.Type, y.Type, StringComparison.Ordinal) &&
        NodeKeyComparer.Instance.Equals(x.Source, y.Source) &&
        NodeKeyComparer.Instance.Equals(x.Target, y.Target) &&
        GraphKeyComparer.Instance.Equals(x.Identity, y.Identity);

    /// <inheritdoc/>
    public int GetHashCode(EdgeKey obj) => HashCode.Combine(
        StringComparer.Ordinal.GetHashCode(obj.Type),
        NodeKeyComparer.Instance.GetHashCode(obj.Source),
        NodeKeyComparer.Instance.GetHashCode(obj.Target),
        GraphKeyComparer.Instance.GetHashCode(obj.Identity));
}
