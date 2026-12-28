// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription;

public class when_handling_before_the_floor_release : a_service_before_the_floor_release
{
    EventStoreSubscriptionContributionOutcome _contribution;
    EventStoreSubscriptionContributionOutcome _withdrawal;

    void Establish() => CommitContribution(Owner);

    async Task Because()
    {
        _contribution = await Contribute();
        _withdrawal = await Withdraw();
    }

    [Fact] void should_refuse_the_contribution_as_not_yet_available() => _contribution.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.NotYetAvailable);
    [Fact] void should_refuse_the_withdrawal_as_not_yet_available() => _withdrawal.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.NotYetAvailable);
    [Fact] void should_not_touch_the_cluster() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
