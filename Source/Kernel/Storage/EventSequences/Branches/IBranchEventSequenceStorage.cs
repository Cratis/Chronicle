// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// Defines the storage of the event log of a rehearsal or branch, which reads its origin's event log up to a position and
/// its own events after it, as one sequence.
/// </summary>
public interface IBranchEventSequenceStorage : IEventSequenceStorage
{
    /// <summary>
    /// Get the position the event log reads the origin up to: the fork point of a branch, or for a rehearsal the tail of
    /// production at its first own event.
    /// </summary>
    /// <returns>The position, or null when only the own events are read.</returns>
    Task<EventSequenceNumber?> GetForkPoint();
}
