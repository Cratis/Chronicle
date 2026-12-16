// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// The kinds of write a changeset queues, in the order a run executes them.
/// </summary>
internal enum GraphPhase
{
    /// <summary>
    /// Delete edges.
    /// </summary>
    DeleteEdge = 1,

    /// <summary>
    /// Delete nodes that have no edges.
    /// </summary>
    DeleteNode = 2,

    /// <summary>
    /// Delete nodes with their edges.
    /// </summary>
    DeleteNodeDetached = 3,

    /// <summary>
    /// Replace nodes by their key.
    /// </summary>
    MakeNodeBare = 4,

    /// <summary>
    /// Create nodes that do not exist.
    /// </summary>
    EnsureNode = 5,

    /// <summary>
    /// Create nodes or write their properties.
    /// </summary>
    WriteNode = 6,

    /// <summary>
    /// Set properties on nodes that exist.
    /// </summary>
    SetNodeProperties = 7,

    /// <summary>
    /// Create edges or write their properties.
    /// </summary>
    WriteEdge = 8,

    /// <summary>
    /// Set properties on edges that exist.
    /// </summary>
    SetEdgeProperties = 9
}
