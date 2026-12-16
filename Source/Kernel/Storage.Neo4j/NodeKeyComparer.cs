// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Compares <see cref="NodeKey"/> values with <see cref="GraphKeyComparer"/>.
/// </summary>
internal sealed class NodeKeyComparer : IEqualityComparer<NodeKey>
{
    /// <summary>
    /// Gets the instance.
    /// </summary>
    public static readonly NodeKeyComparer Instance = new();

    /// <inheritdoc/>
    public bool Equals(NodeKey x, NodeKey y) => string.Equals(x.Label, y.Label, StringComparison.Ordinal) && GraphKeyComparer.Instance.Equals(x.Key, y.Key);

    /// <inheritdoc/>
    public int GetHashCode(NodeKey obj) => HashCode.Combine(StringComparer.Ordinal.GetHashCode(obj.Label), GraphKeyComparer.Instance.GetHashCode(obj.Key));
}
