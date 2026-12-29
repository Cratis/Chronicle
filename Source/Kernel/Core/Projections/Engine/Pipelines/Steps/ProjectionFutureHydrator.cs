// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>Releases referenced events, reading each sequence number at most once in a resolution pass.</summary>
/// <param name="eventSequence">The storage for the projection event sequence.</param>
/// <param name="cancellationToken">The cancellation token for the read.</param>
internal sealed class ProjectionFutureHydrator(IEventSequenceStorage eventSequence, CancellationToken cancellationToken = default)
{
    readonly Dictionary<EventSequenceNumber, Task<AppendedEvent?>> _reads = [];
    readonly Dictionary<(EventSequenceNumber, EventType), Task<AppendedEvent?>> _deliveries = [];

    /// <summary>Reads and releases the referenced event, or returns null when it was redacted.</summary>
    /// <param name="projection">The projection defining how to release the event.</param>
    /// <param name="future">The reference to hydrate.</param>
    /// <returns>The released event, or null when it was redacted.</returns>
    /// <exception cref="MissingEventForProjectionFuture">The event is not in the event sequence.</exception>
    /// <exception cref="ProjectionFutureEventMismatch">Another event is stored at the sequence number.</exception>
    internal Task<AppendedEvent?> Read(IProjection projection, ProjectionFuture future)
    {
        var reference = future.Event.Context;
        var delivery = (reference.SequenceNumber, reference.EventType);
        if (!_deliveries.TryGetValue(delivery, out var released))
        {
            released = Release(projection, reference);
            _deliveries.Add(delivery, released);
        }

        return released;
    }

    /// <summary>Reads the event as it is stored, without releasing it.</summary>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    /// <returns>The stored event, or null when there is none at the sequence number.</returns>
    internal async Task<AppendedEvent?> ReadStoredEvent(EventSequenceNumber sequenceNumber)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var cursor = await eventSequence.GetRange(sequenceNumber, sequenceNumber, cancellationToken: cancellationToken);
        while (await cursor.MoveNext())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (cursor.Current.FirstOrDefault() is { } @event)
            {
                return @event;
            }
        }

        // Some providers stop enumeration rather than throwing on cancellation.
        cancellationToken.ThrowIfCancellationRequested();
        return null;
    }

    async Task<AppendedEvent?> Release(IProjection projection, EventContext reference)
    {
        if (!_reads.TryGetValue(reference.SequenceNumber, out var read))
        {
            read = ReadStoredEvent(reference.SequenceNumber);
            _reads.Add(reference.SequenceNumber, read);
        }

        // Only a redaction confirms that the event is gone. A missing event may come back, and a removed future cannot.
        var stored = await read ?? throw new MissingEventForProjectionFuture(reference.SequenceNumber);
        if (stored.Context.EventType.Id == GlobalEventTypes.Redaction)
        {
            return null;
        }

        if (stored.Context.EventType.Id != reference.EventType.Id || stored.Context.EventSourceId != reference.EventSourceId)
        {
            throw new ProjectionFutureEventMismatch(reference.SequenceNumber);
        }

        using var scope = new StoredFutureReleaseScope();
        if (projection.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            return await projection.ReleaseEvent(reference.EventType, stored);
        }

        return projection is Projection { ReleaseCompatibilityFutureEvent: { } release }
            ? await release(stored)
            : throw new InvalidOperationException("No compatibility release is available for the projection future.");
    }
}
