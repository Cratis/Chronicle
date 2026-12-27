// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents a subscription to an observer.
/// </summary>
/// <param name="ObserverId">The <see cref="ObserverId"/> that the subscription is for.</param>
/// <param name="ObserverKey">The <see cref="ObserverKey"/> that the subscription is for.</param>
/// <param name="EventTypes">Represents the event types for the subscription.</param>
/// <param name="SubscriberType">Type that is subscribing.</param>
/// <param name="SiloAddress">The <see cref="SiloAddress"/> for the subscriber.</param>
/// <param name="Arguments">Optional arguments for the subscriber.</param>
/// <param name="IsReplayable">Whether the observer supports replay scenarios.</param>
/// <param name="Filters">Optional <see cref="ObserverFilters"/> to apply when observing events.</param>
[Immutable]
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.ObserverSubscription")]
public record ObserverSubscription(
    [Id(0)] ObserverId ObserverId,
    [Id(1)] ObserverKey ObserverKey,
    [Id(2)] EventTypeSet EventTypes,
    [Id(3)] Type SubscriberType,
    [Id(4)] SiloAddress SiloAddress,
    [Id(5)] object? Arguments = null,
    [Id(6)] bool IsReplayable = true,
    [Id(7)] ObserverFilters? Filters = null)
{
    /// <summary>
    /// Gets a subscription representing no subscription.
    /// </summary>
    public static readonly ObserverSubscription Unsubscribed = new(ObserverId.Unspecified, ObserverKey.NotSet, [], typeof(NullObserverSubscriber), SiloAddress.Zero, null, true);

    /// <summary>
    /// Gets the connected client instances events fan out to. Client-owned observers hold one
    /// <see cref="ObserverSubscriberTarget"/> per connected client instance, with
    /// <see cref="SiloAddress"/> and <see cref="Arguments"/> mirroring the first target.
    /// Kernel-owned subscriptions have no targets and deliver to <see cref="SiloAddress"/> directly.
    /// </summary>
    [Id(8)]
    public IReadOnlyList<ObserverSubscriberTarget> Targets { get; init; } = [];

    /// <summary>
    /// Gets the event generation delivery policy.
    /// </summary>
    [Id(9)]
    public EventGenerationDelivery GenerationDelivery { get; init; } = EventGenerationDelivery.Compatibility;

    /// <summary>
    /// Gets the identifier of this installation on the observer.
    /// </summary>
    [Id(10)]
    public SubscriptionInstallationId InstallationId { get; init; } = SubscriptionInstallationId.NotSet;

    /// <summary>
    /// Check whether the subscription is subscribed.
    /// </summary>
    public bool IsSubscribed => !ObserverId.Equals(ObserverId.Unspecified) && !Equals(Unsubscribed);

    /// <summary>
    /// Gets a value indicating whether a webhook serves this subscription.
    /// </summary>
    public bool IsServedByWebhook => IsSubscribed && SubscriberType.IsAssignableTo(typeof(IWebhookObserverSubscriber));

    /// <summary>
    /// Gets a value indicating whether a connected client serves this subscription.
    /// </summary>
    public bool IsServedByConnectedClient => IsSubscribed && Targets.Any(target => target.ConnectedClient is not null);

    /// <summary>
    /// Gets a value indicating whether the subscriber is a projection that collapses several event sources onto
    /// one read model document.
    /// </summary>
    /// <remarks>
    /// Such a projection - a join, a constant key or a parent hierarchy - is written to one document out of
    /// order by design, so its writes cannot be guarded on the document's last handled event sequence number and
    /// a redelivered batch would be applied twice.
    /// </remarks>
    public bool IsCollapsingProjection => SubscriberType.IsAssignableTo(typeof(ICollapsingProjectionObserverSubscriber));

    /// <summary>
    /// Gets a value indicating whether the subscriber receives pages spanning partitions.
    /// </summary>
    public bool DeliversPartitionPages => SubscriberType.IsAssignableTo(typeof(IObserverPartitionPageSubscriber));

    /// <summary>
    /// Gets a value indicating whether a client reactor or reducer that did not declare page delivery serves this subscription.
    /// </summary>
    public bool IsClientWithoutPageDelivery => IsSubscribed && SubscriberType.IsAssignableTo(typeof(IAmOwnedByClient)) && !DeliversPartitionPages;

    /// <summary>
    /// Gets a value indicating whether the subscriber is served by a single activation for the whole observer.
    /// </summary>
    public bool IsUnpartitioned => SubscriberType.IsAssignableTo(typeof(IUnpartitionedObserverSubscriber));

    /// <summary>
    /// Gets a value indicating whether a catch up reads the whole event sequence in one walk instead of one step per partition.
    /// </summary>
    /// <remarks>
    /// A subscriber that takes pages spanning partitions is caught up in one walk so its pages are filled. An unpartitioned
    /// subscriber is caught up in one walk as well: every partition is delivered to the same single activation, so a step
    /// per partition would only add a persisted step, a grain and a copy of the observer's event types for every
    /// event source - memory and storage that grow with the number of event sources, not with the work to do.
    /// </remarks>
    public bool CatchesUpInOneSweep => DeliversPartitionPages || IsUnpartitioned;

    /// <summary>
    /// Gets the <see cref="ObserverSubscriberKey"/> that resolves the subscriber a partition's events are
    /// delivered through.
    /// </summary>
    /// <param name="partition">The <see cref="Key">partition</see> the events belong to.</param>
    /// <param name="siloAddress">The <see cref="SiloAddress"/> of the silo the subscriber should run on.</param>
    /// <returns>The <see cref="ObserverSubscriberKey"/> to resolve the subscriber grain with.</returns>
    /// <remarks>
    /// Every path that delivers to a subscriber - live delivery, catch up and replay - resolves its grain through
    /// this method, so they agree on the identity of the activation handling a partition. A subscriber marked with
    /// <see cref="IUnpartitionedObserverSubscriber"/> gets <see cref="ObserverSubscriberKey.AllPartitions"/> in
    /// place of the partition and therefore a single activation for the whole observer; every other subscriber
    /// keeps the partition and therefore an activation per event source.
    /// <para>
    /// A <see cref="IsCollapsingProjection">projection that collapses event sources</see> leaves the silo address out.
    /// Its writes are serialized by a lock in the process of its single activation, and a job that is already running
    /// holds the subscription it started with. With the address in the key, subscribing again from another silo would
    /// give live delivery and that job an activation each, writing the same documents behind different locks.
    /// </para>
    /// </remarks>
    public ObserverSubscriberKey GetSubscriberKeyFor(Key partition, SiloAddress siloAddress)
    {
        EventSourceId eventSourceId = partition?.ToString() ?? EventSourceId.Unspecified;

        if (SubscriberType.IsAssignableTo(typeof(IUnpartitionedObserverSubscriber)))
        {
            eventSourceId = ObserverSubscriberKey.AllPartitions;
        }

        return new(
            ObserverKey.ObserverId,
            ObserverKey.EventStore,
            ObserverKey.Namespace,
            ObserverKey.EventSequenceId,
            eventSourceId,
            (IsCollapsingProjection ? SiloAddress.Zero : siloAddress).ToParsableString());
    }
}
