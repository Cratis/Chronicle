// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription;

public class when_handling_before_the_floor_release : Specification
{
    IGrainFactory _grainFactory;
    EventStoreSubscriptionContributionOutcome _contribution;
    EventStoreSubscriptionContributionOutcome _withdrawal;

    void Establish() => _grainFactory = Substitute.For<IGrainFactory>();

    async Task Because()
    {
        var releases = Substitute.For<IClusterReleases>();
        var storage = Substitute.For<IStorage>();
        var serializer = Substitute.For<IEventSerializer>();
        var options = Options.Create(new ChronicleOptions());
        var principal = Substitute.For<ICurrentPrincipalAccessor>();
        var services = Substitute.For<IServiceProvider>();

        _contribution = await new ContributeToEventStoreSubscription("source", "target", "source", "owner", [new() { Id = "first", Generation = 1 }], EventGenerationDelivery.Compatibility, [])
            .Handle(_grainFactory, storage, serializer, options, principal, releases, services);
        _withdrawal = await new WithdrawEventStoreSubscriptionContribution("source", "target", "source", "owner")
            .Handle(_grainFactory, storage, serializer, options, principal, releases, services);
    }

    [Fact] void should_refuse_the_contribution_as_not_yet_available() => _contribution.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.NotYetAvailable);
    [Fact] void should_refuse_the_withdrawal_as_not_yet_available() => _withdrawal.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.NotYetAvailable);
    [Fact] void should_not_touch_the_cluster() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
