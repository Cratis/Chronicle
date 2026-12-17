// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Thrown when the storage of an ended rehearsal or branch could not be completely removed.
/// </summary>
/// <remarks>
/// It crosses grain boundaries, so it is serialized as this type: callers recognize it by type, and only the scoped
/// namespace is part of what is carried. The individual errors are kept as the inner exception for local diagnostics.
/// </remarks>
/// <param name="scopedNamespace">The namespace of the rehearsal or branch.</param>
/// <param name="errors">The errors encountered while removing storage.</param>
[GenerateSerializer]
public class BranchStorageRemovalFailed(string scopedNamespace, IEnumerable<Exception> errors)
    : Exception($"Removing what '{scopedNamespace}' stored failed; the removal is recorded and will be retried.", new AggregateException(errors))
{
    /// <summary>
    /// Gets the namespace of the rehearsal or branch whose storage could not be removed.
    /// </summary>
    [Id(0)]
    public string ScopedNamespace { get; } = scopedNamespace;
}
