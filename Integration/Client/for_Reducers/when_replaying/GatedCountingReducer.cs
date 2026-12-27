// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.Integration.for_Reducers.when_replaying;

/// <summary>
/// A reducer that counts events. Once the gate is closed it handles the first event source that reaches it, and holds
/// every other one until the gate opens.
/// </summary>
[DependencyInjection.IgnoreConvention]
public class GatedCountingReducer : IReducerFor<ReplayedCount>
{
    readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ConcurrentDictionary<EventSourceId, bool> _reached = new();
    readonly Lock _lock = new();
    bool _closed;

    /// <summary>
    /// Gets the event source that was let through the closed gate.
    /// </summary>
    public EventSourceId? LetThrough { get; private set; }

    /// <summary>
    /// Closes the gate for every event source except the first one that reaches it.
    /// </summary>
    public void Close()
    {
        lock (_lock)
        {
            _closed = true;
        }
    }

    /// <summary>
    /// Opens the gate.
    /// </summary>
    public void Open() => _gate.TrySetResult();

    /// <summary>
    /// Waits until an event source is held at the gate.
    /// </summary>
    /// <param name="timeout">How long to wait.</param>
    /// <returns>Awaitable task.</returns>
    public Task WaitTillHolding(TimeSpan timeout) => _held.Task.WaitAsync(timeout);

    /// <summary>
    /// Checks whether an event source has reached the reducer since the gate closed.
    /// </summary>
    /// <param name="source">The event source.</param>
    /// <returns>True if it has.</returns>
    public bool HasReached(EventSourceId source) => _reached.ContainsKey(source);

    /// <summary>
    /// Counts an event.
    /// </summary>
    /// <param name="event">The event.</param>
    /// <param name="current">The current count.</param>
    /// <param name="context">The event context.</param>
    /// <returns>The new count.</returns>
    public async Task<ReplayedCount?> Added(ReplayNumberAdded @event, ReplayedCount? current, EventContext context)
    {
        if (MustWait(context.EventSourceId))
        {
            _held.TrySetResult();
            await _gate.Task.WaitAsync(TimeSpan.FromSeconds(60));
        }

        return new((current?.Count ?? 0) + 1);
    }

    bool MustWait(EventSourceId source)
    {
        lock (_lock)
        {
            if (!_closed)
            {
                return false;
            }

            _reached[source] = true;
            LetThrough ??= source;
            return LetThrough != source;
        }
    }
}
