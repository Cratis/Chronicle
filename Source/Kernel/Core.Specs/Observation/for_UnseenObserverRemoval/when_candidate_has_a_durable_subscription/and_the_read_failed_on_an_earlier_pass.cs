// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.when_candidate_has_a_durable_subscription;

public class and_the_read_failed_on_an_earlier_pass : given.a_candidate_with_a_record
{
    int _deferred;
    int _afterRecovery;

    async Task Because()
    {
        _deferred = await _removal.Sweep();
        _readFails = false;
        _afterRecovery = await _removal.Sweep();
    }

    [Fact] void should_not_remove_it_on_the_deferred_pass() => _deferred.ShouldEqual(0);
    [Fact] void should_remove_it_on_a_later_healthy_pass() => _afterRecovery.ShouldEqual(1);

    protected override Task Seed()
    {
        _readFails = true;
        return Observer("deferred", Old, Old);
    }
}
