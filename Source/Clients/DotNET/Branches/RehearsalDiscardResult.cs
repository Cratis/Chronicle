// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The storage targets of a rehearsal discard or dry run.
/// </summary>
/// <param name="ScopedNamespace">The rehearsal's namespace, including its observer state.</param>
/// <param name="EventStoreDatabase">The rehearsal's event store database, if present.</param>
/// <param name="ReadModelContainers">The rehearsal's containers in the production namespace's read model sinks.</param>
public record RehearsalDiscardResult(string ScopedNamespace, string? EventStoreDatabase, IEnumerable<string> ReadModelContainers);
