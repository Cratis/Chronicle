// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Keeps production's events in a live rehearsal from every observer that does more than build read models.
/// </summary>
/// <remarks>
/// <para>
/// A live rehearsal's event log holds copies of production's events, in watermark order with the rehearsal's own. A
/// projection or reducer of the rehearsal needs them, to keep the instances it copied from production up to date.
/// Everything else - reactors, webhooks, subscriptions to other event stores - has effects outside the read models,
/// and production has already had them. Those observers never see the copies: the rehearsal's own events are delivered
/// to them and the copies count as handled.
/// </para>
/// </remarks>
public static class ProductionEventsInRehearsals
{
    /// <summary>
    /// Check whether a subscriber is kept from production's events.
    /// </summary>
    /// <param name="subscriber">The subscriber.</param>
    /// <returns>True unless the subscriber builds a read model.</returns>
    public static bool AreHiddenFrom(object subscriber) =>
        subscriber is not (IProjectionObserverSubscriber or ICollapsingProjectionObserverSubscriber or IReducerObserverSubscriber or IReducerPageObserverSubscriber);

    /// <summary>
    /// Get the events of a batch the subscriber is to see.
    /// </summary>
    /// <param name="events">The events of the batch.</param>
    /// <returns>The events that are not copies of production's events.</returns>
    public static IReadOnlyList<AppendedEvent> Without(IEnumerable<AppendedEvent> events) =>
        [.. events.Where(_ => !BranchProvenance.IsMirrored(_.Context.Causation))];

    /// <summary>
    /// Get whether a batch holds copies of production's events.
    /// </summary>
    /// <param name="events">The events of the batch.</param>
    /// <returns>True when any event is a copy.</returns>
    public static bool Holds(IEnumerable<AppendedEvent> events) => events.Any(_ => BranchProvenance.IsMirrored(_.Context.Causation));

    /// <summary>
    /// Account for the copies a subscriber did not see in its result.
    /// </summary>
    /// <param name="result">The <see cref="ObserverSubscriberResult"/> for the events it saw.</param>
    /// <param name="delivered">The events it saw.</param>
    /// <param name="batch">The whole batch.</param>
    /// <returns>The result, having handled the whole batch when it handled every event it saw.</returns>
    public static ObserverSubscriberResult Settled(ObserverSubscriberResult result, IReadOnlyList<AppendedEvent> delivered, IReadOnlyList<AppendedEvent> batch)
    {
        if (result.State != ObserverSubscriberState.Ok || batch.Count == 0)
        {
            return result;
        }

        var handledAll = delivered.Count == 0 || result.LastSuccessfulObservation == delivered[^1].Context.SequenceNumber;
        return handledAll ? result with { LastSuccessfulObservation = batch[^1].Context.SequenceNumber } : result;
    }
}
