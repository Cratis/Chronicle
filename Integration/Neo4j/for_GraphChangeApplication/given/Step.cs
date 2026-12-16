// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Graphs;

namespace Cratis.Chronicle.Neo4j.Integration.for_GraphChangeApplication.given;

/// <summary>
/// Represents one changeset a scenario applies.
/// </summary>
/// <param name="Operations">The operations.</param>
/// <param name="Sequence">The event sequence number.</param>
/// <param name="Owner">The owner.</param>
/// <param name="Generation">The generation the owner writes in.</param>
/// <param name="ReplayGeneration">The replay generation of the owner, or null when it is not replaying.</param>
public record Step(IReadOnlyList<GraphOperation> Operations, long Sequence, string Owner = "owner", long Generation = 0, long? ReplayGeneration = null);
