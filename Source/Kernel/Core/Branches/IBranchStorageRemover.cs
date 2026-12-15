// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Defines a system that deletes what a rehearsal or branch stored once it has ended.
/// </summary>
public interface IBranchStorageRemover
{
    /// <summary>
    /// Delete what a rehearsal or branch stored: a rehearsal's own event store database, or a branch's suffixed collections
    /// and tables in its origin's event store database - event sequences, observers, constraints, jobs and tombstones - and
    /// its read models next to the namespace's.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the rehearsal or branch belongs to.</param>
    /// <param name="scope">The <see cref="BranchScope"/> of the rehearsal or branch.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// What is left of an ended rehearsal or branch is unreachable and only takes space, so a failure is logged rather than thrown.
    /// </remarks>
    Task Remove(EventStoreName eventStore, BranchScope scope);

    /// <summary>
    /// Resolve, validate and, unless previewing, strictly remove the targets of a rehearsal discard.
    /// </summary>
    /// <param name="eventStore">The rehearsal's event store.</param>
    /// <param name="scope">The rehearsal scope.</param>
    /// <param name="otherScopes">Other scopes registered in the same catalog.</param>
    /// <param name="dryRun">Whether to preview without deleting anything.</param>
    /// <returns>The storage targets.</returns>
    /// <exception cref="NotSupportedException">The implementation does not support discarding rehearsals.</exception>
    Task<RehearsalDiscardTargets> DiscardRehearsal(EventStoreName eventStore, BranchScope scope, BranchScope[] otherScopes, bool dryRun) =>
        throw new NotSupportedException();
}
