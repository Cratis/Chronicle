// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>Decides how an exact committed registration can be taken back.</summary>
internal static class EventStoreSubscriptionWithdrawal
{
    /// <summary>The decisions available for a withdrawal.</summary>
    internal enum Action
    {
        /// <summary>Do not append: the registration no longer matches.</summary>
        Changed = 0,

        /// <summary>Do not append: the registration is not live.</summary>
        NotActive = 1,

        /// <summary>Remove the registration, optionally restoring the preceding live definition.</summary>
        Append = 2
    }

    /// <summary>Compares a caller's revision to the committed history and finds what precedes its registration.</summary>
    /// <param name="committed">The committed tail and lifecycle.</param>
    /// <param name="before">The lifecycle immediately before the requested registration.</param>
    /// <param name="sequenceNumber">The position the caller registered.</param>
    /// <param name="lifetimeStart">The beginning of the lifetime the caller joined.</param>
    /// <returns>Whether to append and, if present, the preceding definition to restore.</returns>
    internal static (Action Action, EventStoreSubscriptionDefinition? Restore) Decide(
        EventStoreSubscriptionHistory.Committed committed,
        EventStoreSubscriptionLifecycle before,
        EventSequenceNumber sequenceNumber,
        EventSequenceNumber lifetimeStart)
    {
        if (committed.Tail.IsActualValue && committed.Tail != sequenceNumber) return (Action.Changed, null);
        if (committed.Lifecycle is not EventStoreSubscriptionLifecycle.Live live) return (Action.NotActive, null);
        if (live.LifetimeStart != lifetimeStart || !live.CanWithdrawRegistrationAt(committed.Tail)) return (Action.Changed, null);
        var legacy = (before as EventStoreSubscriptionLifecycle.Live)?.LegacyDefinition;
        return (Action.Append, legacy is null ? null : legacy with { Creator = null, Reservation = null });
    }

    /// <summary>Scopes a compare-and-append to one subscription's lifecycle history.</summary>
    /// <param name="subscription">The subscription identifier.</param>
    /// <param name="predecessor">The last observed lifecycle position.</param>
    /// <returns>The scoped predecessor comparison.</returns>
    internal static ConcurrencyScopes ScopeFor(EventSourceId subscription, EventSequenceNumber predecessor) =>
        new(new Dictionary<EventSourceId, ConcurrencyScope>
        {
            [subscription] = new(predecessor, EventSourceId: true, EventStreamType: null, EventStreamId: null, EventSourceType: null, EventTypes: EventStoreSubscriptionProvenance.ScopeTypes)
        });
}
