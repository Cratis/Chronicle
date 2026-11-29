// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Observation;

/// <summary>
/// Converts between MongoDB and kernel representations of observer states.
/// </summary>
public static class ObserverStateConverters
{
    /// <summary>
    /// Converts a kernel representation of an observer state to its MongoDB representation.
    /// </summary>
    /// <param name="state">The kernel observer state.</param>
    /// <returns>The MongoDB representation of the observer state.</returns>
    public static ObserverState ToMongoDB(this Chronicle.Storage.Observation.ObserverState state) =>
        new()
        {
            Id = state.Identifier,
            Owner = state.Owner,
            PartitionClaims = state.PartitionClaims,
            ObserverWideClaim = state.ObserverWideClaim,
            OwnershipRevision = state.OwnershipRevision,
            TypeSetControl = state.TypeSetControl,
            Initialization = state.Initialization,
            DeliveryFences = state.DeliveryFences,
            AlertLifecycleId = state.AlertLifecycleId,
            AlertRevision = state.AlertRevision,
            AlertDisposition = state.AlertDisposition,
            QuarantineEpisodeId = state.QuarantineEpisodeId,
            WebhookProbe = state.WebhookProbe,
            DurableSubscription = state.DurableSubscription,
            LastHandledEventSequenceNumber = state.LastHandledEventSequenceNumber,
            NextEventSequenceNumber = state.NextEventSequenceNumber,
            TailEventSequenceNumber = state.TailEventSequenceNumber,
            RunningState = state.RunningState,
            ReplayingPartitions = state.ReplayingPartitions,
            CatchingUpPartitions = state.CatchingUpPartitions,
            InFlightPartitions = state.InFlightPartitions,
            FailedPartitionCount = state.FailedPartitionCount,
            IsReplaying = state.IsReplaying,
            SubscribesToAllEvents = state.SubscribesToAllEvents,
            HandledEventCount = state.HandledEventCount,
            HandledEventCountPerEventType = state.HandledEventCountPerEventType.ToDictionary(
                kvp => kvp.Key.Value,
                kvp => kvp.Value.Value)
        };

    /// <summary>
    /// Converts a MongoDB representation of an observer state to its kernel representation.
    /// </summary>
    /// <param name="state">The MongoDB observer state.</param>
    /// <returns>The kernel representation of the observer state.</returns>
    public static Chronicle.Storage.Observation.ObserverState ToKernel(this ObserverState state) =>
        new(
            state.Id,
            state.LastHandledEventSequenceNumber,
            state.RunningState,
            state.ReplayingPartitions.ToHashSet(),
            state.CatchingUpPartitions.ToHashSet(),
            [],
            state.FailedPartitionCount,
            state.IsReplaying,
            state.SubscribesToAllEvents)
        {
            Owner = state.Owner,
            PartitionClaims = state.PartitionClaims,
            ObserverWideClaim = state.ObserverWideClaim,
            OwnershipRevision = state.OwnershipRevision,
            TypeSetControl = state.TypeSetControl,
            Initialization = state.Initialization,
            DeliveryFences = state.DeliveryFences,
            AlertLifecycleId = state.AlertLifecycleId,
            AlertRevision = state.AlertRevision,
            AlertDisposition = state.AlertDisposition,
            QuarantineEpisodeId = state.QuarantineEpisodeId,
            WebhookProbe = state.WebhookProbe,
            DurableSubscription = state.DurableSubscription,
            NextEventSequenceNumber = state.NextEventSequenceNumber,
            TailEventSequenceNumber = state.TailEventSequenceNumber,
            InFlightPartitions = state.InFlightPartitions.ToHashSet(),
            HandledEventCount = state.HandledEventCount,
            HandledEventCountPerEventType = state.HandledEventCountPerEventType.ToDictionary(
                kvp => (Concepts.Events.EventTypeId)kvp.Key,
                kvp => (Concepts.Events.EventCount)kvp.Value)
        };

    /// <summary>
    /// Converts a MongoDB representation of an observer state with a failed partition count to its kernel representation.
    /// </summary>
    /// <param name="state">The MongoDB observer state.</param>
    /// <returns>The kernel representation of the observer state.</returns>
    /// <remarks>
    /// The failed partitions themselves are never embedded through this path - only their count is. A caller that
    /// needs the actual partitions reads them explicitly through <see cref="Cratis.Chronicle.Storage.Observation.IFailedPartitionsStorage"/>.
    /// </remarks>
    public static Chronicle.Storage.Observation.ObserverState ToKernel(this ObserverStateWithFailedPartitionCount state) =>
        new(
            state.Id,
            state.LastHandledEventSequenceNumber,
            state.RunningState,
            state.ReplayingPartitions.ToHashSet(),
            state.CatchingUpPartitions.ToHashSet(),
            [],
            (int)(state.FailedPartitionCountResult.FirstOrDefault()?.Count ?? 0),
            state.IsReplaying,
            state.SubscribesToAllEvents)
        {
            Owner = state.Owner,
            PartitionClaims = state.PartitionClaims,
            ObserverWideClaim = state.ObserverWideClaim,
            OwnershipRevision = state.OwnershipRevision,
            TypeSetControl = state.TypeSetControl,
            Initialization = state.Initialization,
            DeliveryFences = state.DeliveryFences,
            AlertLifecycleId = state.AlertLifecycleId,
            AlertRevision = state.AlertRevision,
            AlertDisposition = state.AlertDisposition,
            QuarantineEpisodeId = state.QuarantineEpisodeId,
            WebhookProbe = state.WebhookProbe,
            DurableSubscription = state.DurableSubscription,
            NextEventSequenceNumber = state.NextEventSequenceNumber,
            TailEventSequenceNumber = state.TailEventSequenceNumber,
            InFlightPartitions = state.InFlightPartitions.ToHashSet(),
            HandledEventCount = state.HandledEventCount,
            HandledEventCountPerEventType = state.HandledEventCountPerEventType.ToDictionary(
                kvp => (Concepts.Events.EventTypeId)kvp.Key,
                kvp => (Concepts.Events.EventCount)kvp.Value)
        };

    /// <summary>
    /// Converts a collection of MongoDB representations of observer states to their kernel representations.
    /// </summary>
    /// <param name="states">The MongoDB observer states.</param>
    /// <returns>The kernel representations of the observer states.</returns>
    public static IEnumerable<Chronicle.Storage.Observation.ObserverState> ToKernel(this IEnumerable<ObserverState> states) =>
        states.Select(ToKernel).ToArray();

    /// <summary>
    /// Converts a collection of MongoDB representations of observer states joined with their failed partition count
    /// to their kernel representations.
    /// </summary>
    /// <param name="states">The MongoDB observer states joined with their failed partition count.</param>
    /// <returns>The kernel representations of the observer states.</returns>
    /// <remarks>
    /// Without this overload, a call on an <see cref="IEnumerable{T}"/> of <see cref="ObserverStateWithFailedPartitionCount"/>
    /// binds to the overload above through covariance, so every element converts through the plain
    /// <see cref="ToKernel(ObserverState)"/> instead - losing the joined count entirely.
    /// </remarks>
    public static IEnumerable<Chronicle.Storage.Observation.ObserverState> ToKernel(this IEnumerable<ObserverStateWithFailedPartitionCount> states) =>
        states.Select(ToKernel).ToArray();
}
