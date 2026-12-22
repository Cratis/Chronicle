// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_WithdrawEventStoreSubscriptionContribution.when_withdrawing;

public class with_a_reserved_target : a_service_supporting_contributions
{
    void Establish() => _storage.ClearReceivedCalls();

    async Task Because() => _outcome = await Withdraw(Source, ReservedStore);

    [Fact] void should_refuse_the_reserved_store() => _outcome.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.KernelOwnedEventStore);
    [Fact] void should_not_access_storage() => _storage.ReceivedCalls().ShouldBeEmpty();
}
