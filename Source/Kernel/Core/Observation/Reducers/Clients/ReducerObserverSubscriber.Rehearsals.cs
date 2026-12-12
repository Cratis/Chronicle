// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Observation.Reducers.Clients;

/// <content>
/// Reducing in a live rehearsal, whose event log holds copies of production's events.
/// </content>
/// <remarks>
/// A reducer folds every event it is given, so it is given only the events that change the rehearsal's version of the
/// instance (see <see cref="OverlaySink.EventsToFold"/>). Before the rehearsal's first event takes an instance over,
/// production's reducer must have handled what the rehearsal saw (see <see cref="ProductionCatchUp"/>).
/// </remarks>
public partial class ReducerObserverSubscriber
{
    /// <summary>
    /// Prepare a batch for reducing in a live rehearsal.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <param name="events">The batch.</param>
    /// <param name="origin">The <see cref="ObservationOrigin"/> of the delivery.</param>
    /// <returns>The events to reduce, or the result of the batch when nothing is to be reduced now.</returns>
    async Task<RehearsalBatch> InRehearsal(Key partition, IReadOnlyList<AppendedEvent> events, ObservationOrigin origin)
    {
        // A replay copies nothing: it rebuilds every instance from the rehearsal's whole event log, so it is not a live overlay.
        if (_pipeline is null || LiveOverlays.Of(_pipeline.Sink) is not { } overlay || events.Count == 0)
        {
            return new(events, null);
        }

        if (storage is not null &&
            ProductionCatchUp.WatermarkToWaitFor(_key, events) is { } watermark &&
            !await ProductionCatchUp.WaitFor(GrainFactory, storage, _key, partition, watermark, _clock))
        {
            return new(events, ProductionCatchUp.NotCaughtUp(events, origin, _clock));
        }

        var folded = await overlay.EventsToFold(partition, events);
        return folded.Count == 0
            ? new(folded, ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber))
            : new(folded, null);
    }

    /// <summary>
    /// The events of a batch to reduce in a rehearsal.
    /// </summary>
    /// <param name="Events">The events to reduce.</param>
    /// <param name="Settled">The result of the batch when nothing is to be reduced now.</param>
    sealed record RehearsalBatch(IReadOnlyList<AppendedEvent> Events, ObserverSubscriberResult? Settled);
}
