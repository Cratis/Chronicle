// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>Removes released values from futures before durable storage.</summary>
internal static class ProjectionFutureReference
{
    /// <summary>Builds a reference without any released event values.</summary>
    /// <param name="future">The deferred future.</param>
    /// <param name="eventSequenceId">The event sequence the event was read from.</param>
    /// <returns>The payload-free reference.</returns>
    internal static ProjectionFuture From(ProjectionFuture future, EventSequenceId eventSequenceId)
    {
        var source = future.Event.Context;
        var context = EventContext.Empty with
        {
            SequenceNumber = source.SequenceNumber,
            EventType = source.EventType,
            EventSourceId = source.EventSourceId,
            ObservationState = source.ObservationState
        };

        // The deferred key does not carry its provenance. Recompute it rather than storing it or a fingerprint.
        return future with
        {
            IsReference = true,
            EventSequenceId = eventSequenceId,
            Event = new AppendedEvent(context, new()),
            ParentKey = new Key(null!, ArrayIndexers.NoIndexers),
            CanonicalParentKey = null
        };
    }
}
