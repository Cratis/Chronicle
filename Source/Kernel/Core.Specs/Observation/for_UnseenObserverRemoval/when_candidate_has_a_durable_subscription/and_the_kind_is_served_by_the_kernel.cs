// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.when_candidate_has_a_durable_subscription;

public class and_the_kind_is_served_by_the_kernel : given.a_candidate_with_a_record
{
    int _result;

    async Task Because() => _result = await _removal.Sweep();

    [Fact] void should_run_the_existing_checks() => GrainOf("kernel").Received().IsSubscribed();
    [Fact] void should_not_ask_the_observer_to_check_its_health() => GrainOf("kernel").DidNotReceive().CheckHealth();
    [Fact] void should_remove_it_when_the_checks_pass() => _result.ShouldEqual(1);

    protected override Task Seed()
    {
        Record("kernel", [], kind: Storage.Observation.ObserverSubscriptionKind.Projection);
        return Observer("kernel", Old, Old);
    }
}
