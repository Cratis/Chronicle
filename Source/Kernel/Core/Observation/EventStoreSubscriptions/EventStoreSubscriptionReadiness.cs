// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Waits for a caller's registration without holding the subscriptions manager's turn.
/// </summary>
/// <param name="eventStore">The target event store storage.</param>
/// <param name="history">The subscription lifecycle reader.</param>
/// <param name="observers">The subscription observers in the source stores.</param>
/// <param name="historyApplies">Whether committed history, rather than the published definition, governs readiness.</param>
internal sealed class EventStoreSubscriptionReadiness(
    IEventStoreStorage eventStore,
    EventStoreSubscriptionHistory history,
    EventStoreSubscriptionObservers observers,
    bool historyApplies = true)
{
    /// <summary>
    /// The result of waiting for a committed registration.
    /// </summary>
    internal enum Outcome
    {
        /// <summary>The committed registration is ready.</summary>
        Ready = 0,

        /// <summary>The registration was not ready before the budget expired.</summary>
        TimedOut = 1,

        /// <summary>A later lifecycle change displaced the registration.</summary>
        Superseded = 2
    }

    /// <summary>
    /// Waits for the requested committed registration, or for the first live definition if not supplied.
    /// </summary>
    /// <param name="id">The subscription identifier.</param>
    /// <param name="timeout">The wait budget.</param>
    /// <param name="sequence">The position at which the requested registration was committed.</param>
    /// <param name="requested">The registration to wait for.</param>
    /// <returns>The readiness outcome.</returns>
    internal Task<Outcome> Wait(EventStoreSubscriptionId id, TimeSpan timeout, EventSequenceNumber? sequence = null, EventStoreSubscriptionDefinition? requested = null) =>
        historyApplies ? WaitForCommitted(id, timeout, sequence, requested) : WaitForPublished(id, timeout, requested);

    async Task<Outcome> WaitForCommitted(EventStoreSubscriptionId id, TimeSpan timeout, EventSequenceNumber? sequence, EventStoreSubscriptionDefinition? requested)
    {
        var polling = new EventStoreSubscriptionPolling(TimeProvider.System, timeout);
        do
        {
            var before = await ReadRegistration(id, sequence, requested);
            if (before.Displaced)
            {
                return Outcome.Superseded;
            }

            if (before.Definition is { } definition)
            {
                sequence ??= before.Tail;
                requested ??= definition;
                if (await PublishedCovers(requested) && await observers.AllEstablished(definition))
                {
                    // Read the contents again: redaction replaces an event without moving its sequence number.
                    var after = await ReadRegistration(id, sequence, requested);
                    if (after.Displaced)
                    {
                        return Outcome.Superseded;
                    }

                    if (after.Tail == before.Tail && EventStoreSubscriptionCoverage.Matches(after.Definition, definition) && await PublishedCovers(requested))
                    {
                        return Outcome.Ready;
                    }
                }
            }
        }
        while (await polling.WaitToRetry() && polling.HasTimeLeft);

        return Outcome.TimedOut;
    }

    async Task<Outcome> WaitForPublished(EventStoreSubscriptionId id, TimeSpan timeout, EventStoreSubscriptionDefinition? requested)
    {
        var polling = new EventStoreSubscriptionPolling(TimeProvider.System, timeout);
        do
        {
            if (await eventStore.EventStoreSubscriptions.Get(id) is { } published && await PublishedRegistrationEstablished(published, requested))
            {
                return Outcome.Ready;
            }
        }
        while (await polling.WaitToRetry() && polling.HasTimeLeft);

        return Outcome.TimedOut;
    }

    async Task<bool> PublishedRegistrationEstablished(EventStoreSubscriptionDefinition published, EventStoreSubscriptionDefinition? requested)
    {
        var coversRequest = requested is null || EventStoreSubscriptionCoverage.Covers(published, requested);
        return coversRequest && await observers.AllEstablished(published);
    }

    async Task<bool> PublishedCovers(EventStoreSubscriptionDefinition requested) =>
        EventStoreSubscriptionCoverage.Covers(await eventStore.EventStoreSubscriptions.Get(requested.Identifier), requested);

    async Task<(EventSequenceNumber Tail, EventStoreSubscriptionDefinition? Definition, bool Displaced)> ReadRegistration(
        EventStoreSubscriptionId id,
        EventSequenceNumber? sequence,
        EventStoreSubscriptionDefinition? requested)
    {
        var displaced = false;
        void Observe(EventSequenceNumber position, EventStoreSubscriptionLifecycle lifecycle)
        {
            if (sequence is not null && position >= sequence && requested is not null &&
                (lifecycle is not EventStoreSubscriptionLifecycle.Live live || !EventStoreSubscriptionCoverage.Covers(live.Definition, requested)))
            {
                displaced = true;
            }
        }

        EventStoreSubscriptionHistory.Committed committed;
        try
        {
            committed = await history.Read(id, Observe);
        }
        catch (Exception)
        {
            // A failed read does not establish readiness or prove that this registration was displaced.
            return (EventSequenceNumber.BeforeFirst, null, false);
        }

        if (sequence is not null && (!committed.Tail.IsActualValue || committed.Tail < sequence))
        {
            return (committed.Tail, null, false);
        }

        return (committed.Tail, committed.Definition, displaced || (requested is not null && !EventStoreSubscriptionCoverage.Covers(committed.Definition, requested)));
    }
}
