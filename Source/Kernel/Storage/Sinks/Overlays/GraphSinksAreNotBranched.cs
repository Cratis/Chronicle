// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// The exception that is thrown when a graph read model is projected in a rehearsal or branch, which graph sinks do not support yet.
/// </summary>
/// <param name="scope">The <see cref="BranchScope"/>.</param>
/// <param name="container">The <see cref="ReadModelContainerName"/> of the graph read model.</param>
public class GraphSinksAreNotBranched(BranchScope scope, ReadModelContainerName container)
    : Exception($"Graph read model '{container}' cannot be projected in '{scope}'. Graph sinks do not overlay an origin yet.");
