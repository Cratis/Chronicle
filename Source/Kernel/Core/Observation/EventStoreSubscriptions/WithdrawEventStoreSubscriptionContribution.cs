// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Withdraws the contribution one owner made to an event store subscription.
/// </summary>
/// <remarks>
/// Only the caller's own contribution can be withdrawn. Withdrawing a contribution that does not exist is accepted and appends nothing.
/// When the withdrawal leaves nothing to deliver, the subscription is removed in the same atomic append.
/// </remarks>
/// <param name="EventStore">The source event store of the subscription. The caller needs read access to it.</param>
/// <param name="TargetEventStore">The target event store that owns the subscription. The caller needs append and manage access to it.</param>
/// <param name="SubscriptionId">The subscription identifier.</param>
/// <param name="Owner">The owner whose contribution to withdraw.</param>
[Command]
[BelongsTo(WellKnownServices.EventStoreSubscriptionContributions)]
public record WithdrawEventStoreSubscriptionContribution(EventStoreName EventStore, EventStoreName TargetEventStore, string SubscriptionId, string Owner)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
    /// <param name="storage">The <see cref="IStorage"/>.</param>
    /// <param name="serializer">The <see cref="IEventSerializer"/>.</param>
    /// <param name="options">The <see cref="IOptions{ChronicleOptions}"/>.</param>
    /// <param name="principalAccessor">The <see cref="ICurrentPrincipalAccessor"/> resolving who withdraws.</param>
    /// <param name="releases">The <see cref="IClusterReleases"/>.</param>
    /// <param name="services">The <see cref="IServiceProvider"/> to resolve the optional event proof and logging from.</param>
    /// <returns>The <see cref="EventStoreSubscriptionContributionOutcome"/>.</returns>
    public Task<EventStoreSubscriptionContributionOutcome> Handle(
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
            return Task.FromResult(EventStoreSubscriptionContributionOutcome.Refused(EventStoreSubscriptionContributionRefusal.KernelOwnedEventStore));
        }

        return EventStoreSubscriptionContributionServiceFactory.Create(grainFactory, storage, serializer, options, releases, services)
            .Withdraw(EventStore, TargetEventStore, new EventStoreSubscriptionId(SubscriptionId), EventStoreSubscriptionContributionServiceFactory.ContributorOf(principalAccessor, options, Owner));
    }
}
