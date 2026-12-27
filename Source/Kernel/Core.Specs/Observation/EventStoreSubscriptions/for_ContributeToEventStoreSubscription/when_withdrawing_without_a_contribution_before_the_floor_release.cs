// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription;

public class when_withdrawing_without_a_contribution_before_the_floor_release : a_service_before_the_floor_release
{
    EventStoreSubscriptionContributionOutcome _withdrawal;

    async Task Because() => _withdrawal = await Withdraw();

    [Fact] void should_accept_the_withdrawal() => _withdrawal.Accepted.ShouldBeTrue();
    [Fact] void should_not_append_any_events() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
