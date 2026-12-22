// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reactors.SideEffects;

/// <summary>
/// Derives the idempotency keys built-in side-effect handlers put on the events a reactor returns.
/// </summary>
internal static class ReactorEffectKeys
{
    static readonly ConcurrentDictionary<ReactorId, byte> _reportedUnkeyed = new();

    /// <summary>
    /// Gets the key for the event at a position in the returned value, or <see langword="null"/> when it is appended unkeyed.
    /// </summary>
    /// <param name="reactorContext">The <see cref="ReactorContext"/> of the delivery.</param>
    /// <param name="eventStore">The <see cref="IEventStore"/> events are appended to.</param>
    /// <param name="index">The zero-based position of the event in the returned value.</param>
    /// <param name="batchIndex">The zero-based batch index for an ordered append, or <see langword="null"/> for other returned effects.</param>
    /// <returns>The derived key, or <see langword="null"/> when there is no delivery or the kernel lacks idempotent appends.</returns>
    /// <exception cref="ReactorEffectKeysNotEstablished">The kernel's capabilities have not been established.</exception>
    internal static IdempotencyKey? ForReturned(ReactorContext reactorContext, IEventStore eventStore, int index, int? batchIndex = null)
    {
        if (reactorContext.Delivery is null) return null;
        var connection = eventStore.Connection;
        var supportUndetermined = IdempotentAppendSupport.IsUndetermined(connection);
        if (!eventStore.EventLog.SupportsIdempotentAppends)
        {
            if (supportUndetermined || IdempotentAppendSupport.IsUndetermined(connection)) throw new ReactorEffectKeysNotEstablished();
            ReportUnkeyed(reactorContext);
            return null;
        }

        return ForReturned(reactorContext.Delivery, index, batchIndex);
    }

    /// <summary>
    /// Adds the derived key, by position, to every event that does not carry one. A key a handler set itself is kept.
    /// </summary>
    /// <param name="reactorContext">The <see cref="ReactorContext"/> of the delivery.</param>
    /// <param name="eventStore">The <see cref="IEventStore"/> events are appended to.</param>
    /// <param name="events">The events in the order the reactor returned them.</param>
    /// <param name="batchIndex">The zero-based batch index for an ordered append, or <see langword="null"/> for other returned effects.</param>
    /// <returns>The events to append.</returns>
    /// <exception cref="IdempotentAppendsNotSupported">An event carries its own key and the kernel lacks idempotent appends.</exception>
    /// <exception cref="ReactorEffectKeysNotEstablished">The kernel's capabilities have not been established.</exception>
    internal static IReadOnlyList<EventForEventSourceId> Apply(ReactorContext reactorContext, IEventStore eventStore, IReadOnlyList<EventForEventSourceId> events, int? batchIndex = null)
    {
        var connection = eventStore.Connection;
        var supportUndetermined = IdempotentAppendSupport.IsUndetermined(connection);
        var supportsKeys = eventStore.EventLog.SupportsIdempotentAppends;
        return Apply(
            reactorContext,
            events,
            supportsKeys,
            requiresUnkeyedGuards: false,
            supportUndetermined: supportUndetermined || IdempotentAppendSupport.IsUndetermined(connection),
            batchIndex: batchIndex);
    }

    /// <summary>
    /// Adds derived keys to a resolved reactor batch only if doing so preserves its concurrency guards.
    /// </summary>
    /// <param name="reactorContext">The context of the delivery.</param>
    /// <param name="events">The events in the order the reactor returned them.</param>
    /// <param name="supportsKeys">Whether the kernel supports keyed batches.</param>
    /// <param name="requiresUnkeyedGuards">Whether the kernel requires an unkeyed append to validate the guards.</param>
    /// <param name="supportUndetermined">Whether the kernel's capabilities have not been established.</param>
    /// <param name="batchIndex">The zero-based batch index for an ordered append, or <see langword="null"/> for other returned effects.</param>
    /// <returns>The events with any applicable derived keys.</returns>
    /// <exception cref="IdempotentAppendsNotSupported">The kernel lacks support for a caller-supplied key.</exception>
    /// <exception cref="KeyedAppendGuardsNotSupported">The kernel cannot guard a batch that carries a caller-supplied key.</exception>
    /// <exception cref="ReactorEffectKeysNotEstablished">The kernel's capabilities have not been established.</exception>
    internal static IReadOnlyList<EventForEventSourceId> Apply(
        ReactorContext reactorContext,
        IReadOnlyList<EventForEventSourceId> events,
        bool supportsKeys,
        bool requiresUnkeyedGuards,
        bool supportUndetermined,
        int? batchIndex = null)
    {
        RequireExplicitKeySupport(events, supportsKeys, requiresUnkeyedGuards);
        if (events.All(_ => _.IdempotencyKey is not null) || reactorContext.Delivery is not { } delivery) return events;

        if (!supportsKeys || requiresUnkeyedGuards)
        {
            if (supportUndetermined) throw new ReactorEffectKeysNotEstablished();
            ReportUnkeyed(reactorContext, requiresUnkeyedGuards);
            return events;
        }

        var result = new List<EventForEventSourceId>(events.Count);
        for (var index = 0; index < events.Count; index++)
        {
            var @event = events[index];
            result.Add(@event.IdempotencyKey is not null ? @event : @event with { IdempotencyKey = ForReturned(delivery, index, batchIndex) });
        }

        return result;
    }

    static IdempotencyKey ForReturned(ReactorDelivery delivery, int index, int? batchIndex) => batchIndex is { } batch
        ? delivery.ReturnedBatchEffectKey(batch, index)
        : delivery.ReturnedEffectKey(index);

    static void RequireExplicitKeySupport(IReadOnlyList<EventForEventSourceId> events, bool supportsKeys, bool requiresUnkeyedGuards)
    {
        if (supportsKeys && !requiresUnkeyedGuards) return;
        if (!events.Any(_ => _.IdempotencyKey is not null)) return;
        if (!supportsKeys) throw new IdempotentAppendsNotSupported();
        throw new KeyedAppendGuardsNotSupported();
    }

    static void ReportUnkeyed(ReactorContext reactorContext, bool requiresUnkeyedGuards = false)
    {
        if (reactorContext.Logger is not { } logger || !_reportedUnkeyed.TryAdd(reactorContext.Delivery!.Reactor, 0)) return;

        if (requiresUnkeyedGuards)
        {
            logger.UnkeyedGuardedReturnedEvents(reactorContext.Delivery.Reactor);
        }
        else
        {
            logger.UnkeyedReturnedEvents(reactorContext.Delivery.Reactor);
        }
    }
}
