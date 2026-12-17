// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Thrown when the storage of an ended rehearsal or branch could not be completely removed.
/// </summary>
/// <param name="scopedNamespace">The namespace of the rehearsal or branch.</param>
/// <param name="errors">The errors encountered while removing storage.</param>
public class BranchStorageRemovalFailed(string scopedNamespace, IEnumerable<Exception> errors)
    : Exception($"Removing what '{scopedNamespace}' stored failed; the removal is recorded and will be retried.", new AggregateException(errors));
