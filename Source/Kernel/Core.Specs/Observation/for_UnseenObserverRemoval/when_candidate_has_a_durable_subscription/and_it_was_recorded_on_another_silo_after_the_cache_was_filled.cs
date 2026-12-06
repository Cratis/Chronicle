// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.when_candidate_has_a_durable_subscription;

public class and_it_was_recorded_on_another_silo_after_the_cache_was_filled : given.a_candidate_with_a_record
{
    async Task Because() => await _removal.Sweep();

    [Fact] async Task should_find_the_record_and_stamp_it() => (await LastSeen("fresh")).ShouldEqual(_time.Now);
    [Fact] void should_not_activate_the_observer() => GrainOf("fresh").DidNotReceive().IsSubscribed();

    protected override Task Seed()
    {
        var silo = Silo(11111);
        Connect(silo, "client");
        Record("fresh", [Target(silo, "client")]);
        return Observer("fresh", Old, Old);
    }
}
