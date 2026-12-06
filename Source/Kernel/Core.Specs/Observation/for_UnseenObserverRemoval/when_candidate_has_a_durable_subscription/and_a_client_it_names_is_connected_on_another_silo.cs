// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.when_candidate_has_a_durable_subscription;

public class and_a_client_it_names_is_connected_on_another_silo : given.a_candidate_with_a_record
{
    async Task Because() => await _removal.Sweep();

    [Fact] async Task should_stamp_it_as_seen() => (await LastSeen("held")).ShouldEqual(_time.Now);
    [Fact] void should_not_ask_the_observer_to_check_its_health() => GrainOf("held").DidNotReceive().CheckHealth();

    protected override Task Seed()
    {
        var recorded = Silo(11111);
        var other = Silo(11112);
        Connect(other, "client");
        Record("held", [Target(recorded, "client")]);
        return Observer("held", Old, Old);
    }
}
