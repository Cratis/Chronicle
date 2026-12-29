// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription;

public class when_withdrawing_with_only_another_contributor_before_the_floor_release : a_service_before_the_floor_release
{
    EventStoreSubscriptionContributionOutcome _withdrawal;

    void Establish() => CommitContribution("other-owner");

    async Task Because() => _withdrawal = await Withdraw();

    [Fact] void should_accept_the_withdrawal() => _withdrawal.Accepted.ShouldBeTrue();
    [Fact] void should_leave_the_other_contribution_untouched() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
