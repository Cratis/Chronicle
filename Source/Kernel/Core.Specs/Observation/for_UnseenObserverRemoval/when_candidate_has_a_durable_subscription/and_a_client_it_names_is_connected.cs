// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.when_candidate_has_a_durable_subscription;

public class and_a_client_it_names_is_connected : given.a_candidate_with_a_record
{
    int _result;

    async Task Because() => _result = await _removal.Sweep();

    [Fact] void should_not_remove_it() => _result.ShouldEqual(0);
    [Fact] async Task should_stamp_it_as_seen() => (await LastSeen("held")).ShouldEqual(_time.Now);
    [Fact] void should_not_ask_the_observer_to_check_its_health() => GrainOf("held").DidNotReceive().CheckHealth();
    [Fact] void should_not_wake_it_to_ask_whether_it_is_subscribed() => GrainOf("held").DidNotReceive().IsSubscribed();

    protected override Task Seed()
    {
        var silo = Silo(11111);
        Connect(silo, "client");
        Record("held", [Target(silo, "client")]);
        return Observer("held", Old, Old);
    }
}
