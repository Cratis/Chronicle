// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.when_contributing;

public class with_a_reserved_source : a_service_supporting_contributions
{
    void Establish() => _storage.ClearReceivedCalls();

    async Task Because() => _outcome = await Contribute(ReservedStore, Target, EventGenerationDelivery.Pinned);

    [Fact] void should_refuse_the_reserved_store() => _outcome.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.KernelOwnedEventStore);
    [Fact] void should_not_access_storage() => _storage.ReceivedCalls().ShouldBeEmpty();
}
