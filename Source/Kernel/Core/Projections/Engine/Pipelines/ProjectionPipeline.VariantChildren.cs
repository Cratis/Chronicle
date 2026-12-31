// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <content>
/// Restores the children of a variant instance when it is created. An instance of a variant exists only from an
/// event that creates it until an event that removes it. The events that add, change and remove its children are
/// appended whether or not the instance exists, so the ones appended while it did not exist have nowhere to go.
/// When the instance is created they are handled again, in the order they were appended, before the event that
/// creates it. Only events of the instance's own event source are restored: they are the ones the event store can
/// find without reading the whole event sequence.
/// </content>
public partial class ProjectionPipeline
{
    static bool IsStoredAsNotInitialized(ExpandoObject state) =>
        ((IDictionary<string, object?>)state).TryGetValue(WellKnownProperties.ReadModelInstanceInitialized, out var initialized) && initialized is false;

    async Task RestoreChildrenWhenCreatingVariantInstance(AppendedEvent @event)
    {
        if (history is null || !projection.IsVariant || !projection.ChildProjections.Any() || !CreatesInstance(@event.Context.EventType))
        {
            return;
        }

        var created = @event.Context.SequenceNumber;
        if (!created.IsActualValue || created == EventSequenceNumber.First)
        {
            return;
        }

        var creating = projection.ForProjection(@event);
        if (await projection.GetKeyResolverFor(creating.Context.EventType)(history, sink, creating) is not ResolvedKey { Key: var key })
        {
            return;
        }

        if (await sink.FindOrDefault(key) is { } existing && !IsStoredAsNotInitialized(existing))
        {
            return;
        }

        var ownEventTypes = projection.OwnEventTypes.Select(eventType => eventType.Id).ToHashSet();
        using var cursor = await history.GetRange(EventSequenceNumber.First, created - 1, @event.Context.EventSourceId);
        while (await cursor.MoveNext())
        {
            foreach (var stored in cursor.Current)
            {
                var eventType = stored.Context.EventType;
                if (ownEventTypes.Contains(eventType.Id) || !projection.ChildProjections.Any(child => child.HasKeyResolverFor(eventType)))
                {
                    continue;
                }

                var released = await Release(stored);
                if (await projection.GetKeyResolverFor(released.Context.EventType)(history, sink, projection.ForProjection(released)) is not ResolvedKey { Key: var parent } ||
                    !Equals(parent.Value, key.Value))
                {
                    continue;
                }

                await PerformSteps(released, null, isReplayRetry: false, restoresChildrenBefore: created);
            }
        }
    }

    bool CreatesInstance(EventType eventType)
    {
        var operation = projection.GetOperationTypeFor(eventType);
        return operation.HasFlag(ProjectionOperationType.From) &&
            !operation.HasFlag(ProjectionOperationType.ChildrenAffected) &&
            !operation.HasFlag(ProjectionOperationType.Join) &&
            !operation.HasFlag(ProjectionOperationType.UpdateOnly);
    }

    async Task<AppendedEvent> Release(AppendedEvent stored)
    {
        if (projection.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            var pin = projection.EventTypes.FirstOrDefault(eventType => eventType.Id == stored.Context.EventType.Id) ?? stored.Context.EventType;
            return await projection.ReleaseEvent(pin, stored);
        }

        return projection is Projection { ReleaseCompatibilityFutureEvent: { } release } ? await release(stored) : stored;
    }
}
