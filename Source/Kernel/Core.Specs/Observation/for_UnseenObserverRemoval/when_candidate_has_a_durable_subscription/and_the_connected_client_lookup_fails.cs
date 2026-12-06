// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.when_candidate_has_a_durable_subscription;

public class and_the_connected_client_lookup_fails : given.a_candidate_with_a_record
{
    int _result;

    async Task Because() => _result = await _removal.Sweep();

    [Fact] void should_not_remove_it() => _result.ShouldEqual(0);
    [Fact] async Task should_not_stamp_it() => (await LastSeen("unknown")).ShouldEqual(Old);
    [Fact] void should_not_ask_the_observer_to_check_its_health() => GrainOf("unknown").DidNotReceive().CheckHealth();
    [Fact] void should_not_ask_the_remover() => _removeCalls.ShouldEqual(0);

    protected override Task Seed()
    {
        var silo = Silo(11111);
        _lookupFails = true;
        Record("unknown", [Target(silo, "client")]);
        return Observer("unknown", Old, Old);
    }
}
