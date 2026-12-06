// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.when_candidate_has_a_durable_subscription;

public class and_the_record_is_stale_in_every_namespace : given.a_candidate_with_a_record
{
    int _result;

    async Task Because() => _result = await _removal.Sweep();

    [Fact] void should_not_remove_it() => _result.ShouldEqual(0);
    [Fact] void should_not_ask_the_remover() => _removeCalls.ShouldEqual(0);
    [Fact] void should_ask_the_observer_in_the_first_namespace_to_check_its_health_once() => GrainOf("stale", First).Received(1).CheckHealth();
    [Fact] void should_ask_the_observer_in_the_second_namespace_to_check_its_health_once() => GrainOf("stale", Second).Received(1).CheckHealth();

    protected override Task Seed()
    {
        var silo = Silo(11111);
        Record("stale", [Target(silo, "gone")]);
        return Observer("stale", Old, Old);
    }
}
