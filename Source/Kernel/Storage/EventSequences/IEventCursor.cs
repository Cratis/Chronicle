// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Defines a cursor API for walking through events.
/// </summary>
public interface IEventCursor : IDisposable
{
    /// <summary>
    /// Gets the current events, if any.
    /// </summary>
    /// <returns>Collection of current <see cref="AppendedEvent">events</see>.</returns>
    IEnumerable<AppendedEvent> Current { get; }

    /// <summary>
    /// Move to the next part in the cursor.
    /// </summary>
    /// <returns>True if <see cref="Current"/> holds at least one event, false only when there are no more events.</returns>
    /// <exception cref="OperationCanceledException">The read was cancelled. A cursor over events that are already in memory has nothing to cancel.</exception>
    Task<bool> MoveNext();
}
