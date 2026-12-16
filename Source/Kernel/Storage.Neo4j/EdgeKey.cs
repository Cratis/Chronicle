// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Identifies an edge within one changeset.
/// </summary>
/// <param name="Type">The edge type.</param>
/// <param name="Source">The source node.</param>
/// <param name="Target">The target node.</param>
/// <param name="Identity">The identity as the driver sends it, or null when the edge type has none.</param>
internal readonly record struct EdgeKey(string Type, NodeKey Source, NodeKey Target, object? Identity);
