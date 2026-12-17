// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Defines a system that merges a rehearsal or branch into its origin.
/// </summary>
public interface IBranchMerger
{
    /// <summary>
    /// Merge a rehearsal or branch into its origin, which ends it and deletes what it stored.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="scope">The <see cref="BranchScope"/> of the rehearsal or branch.</param>
    /// <param name="selection">
    /// The sequence numbers of the events in the event log of the rehearsal or branch to merge; empty merges every event
    /// of every event sequence.
    /// </param>
    /// <returns>How many events were merged.</returns>
    /// <remarks>
    /// Once the events are merged and the Merged status is recorded, the merge returns even if deleting its storage fails;
    /// the catalog will retry the deletion.
    /// </remarks>
    /// <exception cref="BranchNotFoundForScope">Nothing open matches the scope.</exception>
    /// <exception cref="RehearsalMergeNotAllowed">The rehearsal was not registered to allow merging.</exception>
    /// <exception cref="BranchIsNotOpen">The branch has ended.</exception>
    /// <exception cref="BranchMergeSelectionNotFound">A selected event does not exist.</exception>
    /// <exception cref="BranchMergeConflicts">The origin changed an event source the rehearsal or branch also changed.</exception>
    /// <exception cref="BranchMergeAppendFailed">The origin refused the merged events.</exception>
    Task<int> Merge(EventStoreName eventStore, BranchScope scope, IEnumerable<EventSequenceNumber> selection);
}
