// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Contributes the event types one owner needs to an event store subscription, without overwriting what other owners contributed.
/// </summary>
/// <remarks>
/// The subscription delivers the union of registered event types and every live contribution. A contribution that lists no event
/// types is refused. Recording is refused with <see cref="EventStoreSubscriptionContributionRefusal.NotYetAvailable"/>
/// until every silo of the cluster runs a release that folds contributions.
/// </remarks>
/// <param name="EventStore">The source event store, whose outbox the subscription reads. The caller needs read access to it.</param>
/// <param name="TargetEventStore">The target event store that owns the subscription. The caller needs append and manage access to it.</param>
/// <param name="SubscriptionId">The subscription identifier.</param>
/// <param name="Owner">The opaque identifier the caller chose for itself. A later contribution by the same owner replaces its earlier one.</param>
/// <param name="EventTypes">The event types this owner needs.</param>
/// <param name="GenerationDelivery">The generation delivery policy this owner requires.</param>
/// <param name="NamedTags">The named-tag filter this owner requires. Empty means every event of the contributed types.</param>
[Command]
[BelongsTo(WellKnownServices.EventStoreSubscriptionContributions)]
public record ContributeToEventStoreSubscription(
    EventStoreName EventStore,
    EventStoreName TargetEventStore,
    string SubscriptionId,
    string Owner,
    IEnumerable<Contracts.Events.EventType> EventTypes,
    EventGenerationDelivery GenerationDelivery,
    IEnumerable<Contracts.Events.NamedTag> NamedTags)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
    /// <param name="storage">The <see cref="IStorage"/>.</param>
    /// <param name="serializer">The <see cref="IEventSerializer"/>.</param>
    /// <param name="options">The <see cref="IOptions{ChronicleOptions}"/>.</param>
    /// <param name="principalAccessor">The <see cref="ICurrentPrincipalAccessor"/> resolving who contributes.</param>
    /// <param name="releases">The <see cref="IClusterReleases"/>.</param>
    /// <param name="services">The <see cref="IServiceProvider"/> to resolve the optional event proof and logging from.</param>
    /// <returns>The <see cref="EventStoreSubscriptionContributionOutcome"/>.</returns>
    /// <exception cref="EventTypeGenerationNotRegisteredForObserver">The source event store does not exist for a pinned contribution.</exception>
    /// <exception cref="EventStoreSubscriptionSourceNameIsAmbiguous">The source event store of a pinned contribution is registered only in other casings, and in more than one.</exception>
    public async Task<EventStoreSubscriptionContributionOutcome> Handle(
        IGrainFactory grainFactory,
        IStorage storage,
        IEventSerializer serializer,
        IOptions<ChronicleOptions> options,
        ICurrentPrincipalAccessor principalAccessor,
        IClusterReleases releases,
        IServiceProvider services)
    {
        if (EventStoreSubscriptionContributionService.IsReserved(EventStore) || EventStoreSubscriptionContributionService.IsReserved(TargetEventStore))
        {
            return EventStoreSubscriptionContributionOutcome.Refused(EventStoreSubscriptionContributionRefusal.KernelOwnedEventStore);
        }

        var service = EventStoreSubscriptionContributionServiceFactory.Create(grainFactory, storage, serializer, options, releases, services);
        var types = EventTypes.Select(et => new EventType(et.Id, et.Generation, et.Tombstone)).ToArray();
        if (GenerationDelivery == EventGenerationDelivery.Pinned && types.Length > 0 && SubscriptionContributionsFloor.IsReached(releases))
        {
            EventStoreSubscriptionGenerationValidation.ValidatePins(types);

            // Getting a store registers it, so a source that does not exist yet is refused before it is looked up.
            var source = await storage.GetRegisteredSource(new EventStoreSubscriptionId(SubscriptionId), EventStore, types[0]);

            foreach (var pin in types.Distinct())
            {
                await EventStoreSubscriptionGenerationValidation.GetExactSchema(storage.GetEventStore(source).EventTypes, pin);
                await EventStoreSubscriptionGenerationValidation.GetExactSchema(storage.GetEventStore(TargetEventStore).EventTypes, pin);
            }
        }

        var contributor = EventStoreSubscriptionContributionServiceFactory.ContributorOf(principalAccessor, options, Owner);
        return await service.Contribute(
            TargetEventStore,
            new EventStoreSubscriptionId(SubscriptionId),
            new EventStoreSubscriptionContributed(Owner, contributor.Principal, EventStore, types)
            {
                GenerationDelivery = GenerationDelivery,
                NamedTags = NamedTags.Select(tag => new EventStoreSubscriptionTag(tag.Name, tag.Value)).ToArray()
            });
    }
}
