// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Storage targeted by a rehearsal discard.
/// </summary>
/// <param name="ScopedNamespace">The rehearsal's namespace, including its observer state.</param>
/// <param name="EventStoreDatabase">The rehearsal's event store database, if present.</param>
/// <param name="ReadModelContainers">The container names in the production namespace's read model sinks.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Branches.RehearsalDiscardTargets")]
public record RehearsalDiscardTargets(
    [property: Id(0)] string ScopedNamespace,
    [property: Id(1)] string? EventStoreDatabase,
    [property: Id(2)] IEnumerable<string> ReadModelContainers);
