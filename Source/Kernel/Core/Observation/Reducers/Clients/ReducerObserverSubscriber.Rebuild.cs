// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.Clients;

/// <content>
/// Partial for rebuilding the read model of one partition from its first event, without touching the stored one until the commit.
/// </content>
/// <remarks>
/// The rebuild lives in this activation only. When the activation is lost, the next delivery is answered with
/// <see cref="PartitionRebuildAnswer.SessionLost"/> and the rebuild starts over, so later events are never folded onto an empty read model.
/// </remarks>
public partial class ReducerObserverSubscriber
{
    RebuildSession? _rebuild;

    static ObserverSubscriberResult SessionLost() =>
        ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable) with { Rebuild = PartitionRebuildAnswer.SessionLost };

    async Task<ObserverSubscriberResult> OnNextInRebuild(Key partition, IReadOnlyList<AppendedEvent> events, PartitionRebuildDelivery rebuild, ObserverSubscriberContext context)
    {
        if (events.Count == 0 || context.ReplayEpoch is not { } epoch)
        {
            return SessionLost();
        }

        var last = events[^1].Context.SequenceNumber;
        if (rebuild.CommitAt is { } bound)
        {
            return Held(partition, epoch) is { } finished && finished.Position == last
                ? await CommitRebuild(finished, events, bound, context)
                : SessionLost();
        }

        // Starting over always starts empty, also when the same replay already folded something here.
        var session = rebuild.After.IsActualValue ? Held(partition, epoch) : new RebuildSession(partition, epoch);
        if (session is null)
        {
            return SessionLost();
        }

        if (session.Position.IsActualValue && last <= session.Position)
        {
            return ObserverSubscriberResult.Ok(last) with { Rebuild = PartitionRebuildAnswer.Folded };
        }

        return session.Position == rebuild.After
            ? await FoldInRebuild(session, events, context)
            : SessionLost();
    }

    RebuildSession? Held(Key partition, ReplayEpoch epoch) =>
        _rebuild is { } held && held.Epoch == epoch && Equals(held.Partition.Value, partition.Value) ? held : null;

    async Task<ObserverSubscriberResult> FoldInRebuild(RebuildSession session, IReadOnlyList<AppendedEvent> events, ObserverSubscriberContext context)
    {
        // Held again only when every page succeeded, so a failure or an exception can never leave a half folded batch behind.
        _rebuild = null;
        var result = await DeliverWithinBounds(
            session.Partition,
            events,
            context,
            async page =>
            {
                var folded = page as IReadOnlyList<AppendedEvent> ?? [.. page];
                var pageResult = await DeliverPartition(session.Partition, folded, context, session);
                if (pageResult.State == ObserverSubscriberState.Ok)
                {
                    session.Position = folded[^1].Context.SequenceNumber;
                }

                return pageResult;
            });

        if (result.State != ObserverSubscriberState.Ok)
        {
            // Pages folded before the failure are gone with the session, so they are not progress.
            return result with { LastSuccessfulObservation = EventSequenceNumber.Unavailable, Rebuild = PartitionRebuildAnswer.SessionLost };
        }

        _rebuild = session;
        return result with { Rebuild = PartitionRebuildAnswer.Folded };
    }

    async Task<ObserverSubscriberResult> CommitRebuild(RebuildSession session, IReadOnlyList<AppendedEvent> events, EventSequenceNumber bound, ObserverSubscriberContext context)
    {
        _rebuild = null;
        if (!await PrepareDelivery(new ClientDeliveryWait(_clock, logger, _key, session.Partition, _metrics), context) || _pipeline is null)
        {
            return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Delivery expired before the rebuilt read model was stored") with { Rebuild = PartitionRebuildAnswer.SessionLost };
        }

        var outcome = await _pipeline.Replace(new ReducerContext(events, session.Partition), session.Sink.State, bound, await IsWatched());
        if (outcome.Result == IsolatedReplaceResult.Superseded)
        {
            return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The stored read model covers later events than the rebuilt one") with { Rebuild = PartitionRebuildAnswer.Superseded };
        }

        return await NotifyChange(
            ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber) with { Rebuild = PartitionRebuildAnswer.Committed },
            outcome.Notification);
    }

    /// <summary>
    /// Represents the read model of one partition while a replay rebuilds it.
    /// </summary>
    /// <param name="partition">The partition being rebuilt.</param>
    /// <param name="epoch">The replay that rebuilds it.</param>
    sealed class RebuildSession(Key partition, ReplayEpoch epoch)
    {
        /// <summary>
        /// Gets the partition being rebuilt.
        /// </summary>
        public Key Partition { get; } = partition;

        /// <summary>
        /// Gets the replay that rebuilds the partition.
        /// </summary>
        public ReplayEpoch Epoch { get; } = epoch;

        /// <summary>
        /// Gets the sink holding the read model rebuilt so far.
        /// </summary>
        public PartitionRebuildSink Sink { get; } = new(partition);

        /// <summary>
        /// Gets or sets the last event folded. The sink's own watermark stays behind when an event changes nothing.
        /// </summary>
        public EventSequenceNumber Position { get; set; } = EventSequenceNumber.Unavailable;
    }
}
