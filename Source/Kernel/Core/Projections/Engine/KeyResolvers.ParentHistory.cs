// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Projections.Engine;

public partial class KeyResolvers
{
    static KeyResolver WithParentHistoryBound(KeyResolver resolver) => async (storage, sink, @event) =>
    {
        using var scope = ParentKeyResolutionScope.ForChild(@event.Context.SequenceNumber);
        return await resolver(storage, sink, @event);
    };

    static IEnumerable<EventType> ParentHierarchyEventTypes(IProjection projection) =>
        projection.OwnEventTypes
            .Concat(RecursiveChildProjections.Of(projection).SelectMany(child => child.OwnEventTypes))
            .Distinct();

    /// <summary>
    /// Resolves ancestors strictly before the original child, or through the releasing parent event
    /// inclusive for deferred children. Later parent-key changes in a replay page are excluded.
    /// </summary>
    /// <param name="parentKey">The parent key whose event source holds the parent events.</param>
    /// <param name="parentProjection">The parent projection.</param>
    /// <param name="eventSequenceStorage">The event sequence storage to read parent history from.</param>
    /// <param name="sink">The sink used when a parent candidate defers.</param>
    /// <returns>The parent event, or the key failure when only parent events with an unusable key exist within the boundary.</returns>
    async Task<ParentEventResult?> TryResolveParentEventFromSequence(
        Key parentKey,
        IProjection parentProjection,
        Storage.EventSequences.IEventSequenceStorage eventSequenceStorage,
        Storage.Sinks.ISink sink)
    {
        EventSourceId source = parentKey.Value?.ToString()!;
        var types = ParentHierarchyEventTypes(parentProjection).Select(type => type.Id).ToArray();
        var from = ParentKeyResolutionScope.Current.SequenceNumber;
        var inclusive = ParentKeyResolutionScope.Current.Inclusive;
        ParentEventResult? unusable = null;
        while (inclusive || from > EventSequenceNumber.First)
        {
            var upTo = inclusive ? from : from - 1;
            var candidate = await FoldParentHistorySink.ReadCandidate(eventSequenceStorage, sink, source, types, from, upTo);
            if (candidate is null)
            {
                break;
            }

            var resolved = await TryResolveParentCandidate(parentProjection, eventSequenceStorage, sink, candidate);
            if (resolved?.ParentEvent is not null)
            {
                return resolved;
            }

            unusable ??= resolved;

            // Fetch further back only after a candidate defers or has an unusable key, never the whole source history.
            from = candidate.Context.SequenceNumber;
            inclusive = false;
        }
        return unusable;
    }

    async Task<ParentEventResult?> TryResolveParentCandidate(IProjection parentProjection, Storage.EventSequences.IEventSequenceStorage storage, Storage.Sinks.ISink sink, AppendedEvent candidate)
    {
        var projection = RecursiveChildProjections.OwnerOf(parentProjection, candidate.Context.EventType.Id);
        var eventType = projection.EventTypes.FirstOrDefault(type => type.Id == candidate.Context.EventType.Id);
        if (eventType is null)
        {
            return null;
        }
        candidate = await projection.ReleaseEvent(eventType, candidate);
        candidate = projection.ForProjection(candidate);
        var result = await projection.GetKeyResolverFor(eventType)(storage, sink, candidate);
        if (result is ResolvedKey)
        {
            return new ParentEventResult(candidate, null);
        }
        if (TemporalFailureOf(result) is { } unusable)
        {
            // Only the reason travels on. The future belongs to the historical event, not to the one being resolved.
            return new ParentEventResult(null, unusable);
        }

        logger.FromParentHierarchySkippingDeferredParentEvent(candidate.Context.SequenceNumber.Value);
        return null;
    }
}
