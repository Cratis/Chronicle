// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;
using Cratis.Chronicle.Releases;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

public abstract class a_service_supporting_contributions : a_service_that_can_add
{
    protected const string Owner = "owner";
    protected const string ReservedStore = "sYsTeM+physical";
    protected static readonly EventStoreSubscriptionId _id = new("subscription");
    protected static readonly EventType _first = new("first", 1);
    readonly IOptions<ChronicleOptions> _options = Options.Create(new ChronicleOptions { Observers = new() { SubscriptionReadyTimeout = 0 } });
    readonly ICurrentPrincipalAccessor _principal = Substitute.For<ICurrentPrincipalAccessor>();
    readonly IServiceProvider _services = Substitute.For<IServiceProvider>();
    readonly IClusterReleases _releases = Substitute.For<IClusterReleases>();
    private protected EventStoreSubscriptionContributionOutcome _outcome;

    void Establish() => _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SubscriptionContributions, 1)], 0, 0));

    private protected Task<EventStoreSubscriptionContributionOutcome> Contribute(string source, string target, EventGenerationDelivery generationDelivery) =>
        new ContributeToEventStoreSubscription(source, target, _id.Value, Owner, [new() { Id = _first.Id.Value, Generation = 1 }], generationDelivery, [])
            .Handle(_grainFactory, _storage, _committed.Serializer, _options, _principal, _releases, _services);

    private protected Task<EventStoreSubscriptionContributionOutcome> Withdraw(string source, string target) =>
        new WithdrawEventStoreSubscriptionContribution(source, target, _id.Value, Owner)
            .Handle(_grainFactory, _storage, _committed.Serializer, _options, _principal, _releases, _services);
}
