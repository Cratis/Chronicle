// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// Returns the events as a single batch, and then either ends or fails the way the spec says.
/// </summary>
/// <param name="events">The events to return.</param>
/// <param name="failure">Creates the exception to fail with after the events, or null to end normally.</param>
public class an_event_cursor_that_reads_once(AppendedEvent[] events, Func<Exception>? failure) : IEventCursor
{
    bool _read;

    public IEnumerable<AppendedEvent> Current => events;

    public Task<bool> MoveNext()
    {
        if (!_read && events.Length > 0)
        {
            _read = true;
            return Task.FromResult(true);
        }

        return failure is null ? Task.FromResult(false) : Task.FromException<bool>(failure());
    }

    public void Dispose()
    {
    }
}
