// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Identifies a node within one changeset: its label and its key as the driver sends it.
/// </summary>
/// <param name="Label">The node label.</param>
/// <param name="Key">The key, converted with <see cref="Neo4jValues"/>.</param>
internal readonly record struct NodeKey(string Label, object? Key);
