// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.when_contributing;

public class and_the_subscription_is_removed_after_commit : an_append_racing_a_policy_change
{
    void Establish() => CommitThen(new EventStoreSubscriptionRemoved());

    async Task Because() => _outcome = await Contribute(Source, Target, EventGenerationDelivery.Compatibility);

    [Fact] void should_accept_the_contribution() => _outcome.Accepted.ShouldBeTrue();
    [Fact] void should_report_not_ready_after_removal() => _outcome.Ready.ShouldBeFalse();
}
