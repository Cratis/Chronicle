// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Represents one queued write.
/// </summary>
/// <param name="Phase">The <see cref="GraphPhase"/>.</param>
/// <param name="Name">The label of the node or the type of the edge.</param>
/// <param name="Node">The node it writes, or null for an edge.</param>
/// <param name="Edge">The edge it writes, or null for a node.</param>
/// <param name="Row">The row the statement of its group takes.</param>
internal sealed record GraphAction(GraphPhase Phase, string Name, NodeKey? Node, EdgeKey? Edge, Dictionary<string, object?> Row)
{
    /// <summary>
    /// Create an action on a node.
    /// </summary>
    /// <param name="phase">The <see cref="GraphPhase"/>.</param>
    /// <param name="node">The <see cref="NodeKey"/>.</param>
    /// <param name="row">The row.</param>
    /// <returns>The <see cref="GraphAction"/>.</returns>
    public static GraphAction OnNode(GraphPhase phase, NodeKey node, Dictionary<string, object?> row) => new(phase, node.Label, node, null, row);

    /// <summary>
    /// Create an action on an edge.
    /// </summary>
    /// <param name="phase">The <see cref="GraphPhase"/>.</param>
    /// <param name="edge">The <see cref="EdgeKey"/>.</param>
    /// <param name="row">The row.</param>
    /// <returns>The <see cref="GraphAction"/>.</returns>
    public static GraphAction OnEdge(GraphPhase phase, EdgeKey edge, Dictionary<string, object?> row) => new(phase, edge.Type, null, edge, row);
}
