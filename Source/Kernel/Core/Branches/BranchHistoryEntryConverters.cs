// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Converts between the lifecycle events of rehearsals and branches and what clients see of them.
/// </summary>
internal static class BranchHistoryEntryConverters
{
    /// <summary>
    /// Get the event source the lifecycle events of a rehearsal or branch are appended for.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The <see cref="EventSourceId"/>.</returns>
    internal static EventSourceId EventSourceFor(BranchName name, BranchId id) => $"{name}/{id}";

    /// <summary>
    /// Convert an appended lifecycle event to what clients see.
    /// </summary>
    /// <param name="event">The <see cref="AppendedEvent"/>.</param>
    /// <returns>The <see cref="BranchHistoryEntry"/>.</returns>
    internal static BranchHistoryEntry ToBranchHistoryEntry(AppendedEvent @event) => new(
        @event.Context.SequenceNumber.Value,
        @event.Context.EventType.Id.Value,
        @event.Context.Occurred,
        JsonSerializer.Serialize(@event.Content));
}
