// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.when_contributing;

public class with_an_empty_registration_and_a_later_contribution : an_append_racing_a_policy_change
{
    void Establish()
    {
        _committed.Commit(_id, new EventStoreSubscriptionAdded(Source, []));
        CommitThen(new EventStoreSubscriptionContributed("another-owner", null, Source, [new("second", 1)]));
    }

    async Task Because() => _outcome = await Contribute(Source, Target, EventGenerationDelivery.Compatibility);

    [Fact] void should_accept_the_contribution() => _outcome.Accepted.ShouldBeTrue();
    [Fact] void should_report_the_contributed_policy_ready() => _outcome.Ready.ShouldBeTrue();
}
