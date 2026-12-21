// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Testing.Graphs;

/// <summary>
/// Exception that gets thrown when a graph targeted by name is asked for a node or an edge it does not declare.
/// </summary>
/// <param name="graph">The name of the graph.</param>
/// <param name="name">The node label or edge type.</param>
public class GraphDoesNotDeclareElement(string graph, string name)
    : Exception($"The graph '{graph}' does not declare the node label or edge type '{name}'. A call targeting a graph by name never falls back to another graph.");
