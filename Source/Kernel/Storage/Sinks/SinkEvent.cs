// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Represents the handling of one event by one projection or reducer, so a sink that queues writes knows which of them belong together.
/// </summary>
/// <param name="partition">The partition the event was delivered for.</param>
/// <param name="position">The sequence number of the delivered event.</param>
/// <remarks>
/// When a queued write is rejected, an event that started after it may have been computed from state that was never stored.
/// The sink then refuses that whole event before any of it is written, so handling it again does not count it twice.
/// </remarks>
public abstract class SinkEvent(Key partition, EventSequenceNumber position) : IDisposable
{
    /// <summary>
    /// Gets the partition the event was delivered for.
    /// </summary>
    public Key Partition { get; } = partition;

    /// <summary>
    /// Gets the sequence number of the delivered event.
    /// </summary>
    public EventSequenceNumber Position { get; } = position;

    /// <summary>Gets whether the sink has refused the event before it can be handled.</summary>
    public virtual bool IsRefused => false;

    /// <summary>
    /// Ends the event and tells whether it has to be handled again.
    /// </summary>
    /// <returns>The failure to report for the event when the sink refused it; otherwise null.</returns>
    /// <remarks>
    /// A rejection that comes after this call is reported by the sink, with the other failures of its queue.
    /// </remarks>
    public abstract FailedPartition? End();

    /// <inheritdoc/>
    public abstract void Dispose();
}
