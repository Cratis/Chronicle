// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences;

public partial interface IEventSequence
{
    /// <summary>Fences all requested event sources for a merge, or none if any are already fenced by another merge.</summary>
    /// <param name="token">The merge's token.</param>
    /// <param name="eventSources">The event sources to fence.</param>
    /// <returns>The sources held by another merge, or an empty collection if the fence was acquired.</returns>
    Task<IReadOnlyCollection<EventSourceId>> FenceForMerge(Guid token, IReadOnlyCollection<EventSourceId> eventSources);

    /// <summary>Appends an idempotent merge batch only while the merge still holds its fence.</summary>
    /// <param name="token">The merge's token.</param>
    /// <param name="events">The events to append.</param>
    /// <param name="idempotencyKeys">The keys corresponding to the events.</param>
    /// <param name="correlationId">The correlation identity.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity causing the events.</param>
    /// <param name="concurrencyScopes">The concurrency checks for the batch.</param>
    /// <returns>The batch settlement result.</returns>
    Task<IdempotentAppendManyResult> AppendMergeBatch(Guid token, IEnumerable<EventToAppend> events, IReadOnlyList<IdempotencyKey?> idempotencyKeys, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScopes concurrencyScopes);

    /// <summary>Releases the fence for the given merge, if still held.</summary>
    /// <param name="token">The merge's token.</param>
    /// <returns>Awaitable task.</returns>
    Task ReleaseMergeFence(Guid token);
}
