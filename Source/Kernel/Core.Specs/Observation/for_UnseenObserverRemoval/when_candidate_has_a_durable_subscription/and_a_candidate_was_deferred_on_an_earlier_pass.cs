// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.when_candidate_has_a_durable_subscription;

public class and_a_candidate_was_deferred_on_an_earlier_pass : given.a_candidate_with_a_record
{
    int _deferred;
    int _afterRepair;

    async Task Because()
    {
        // Pass 1: the lookup cannot tell, so the candidate is deferred.
        _deferred = await _removal.Sweep();

        // Pass 2: the lookup works and finds nobody; the observer is asked to repair, which records the time and drops the record.
        _lookupFails = false;
        GrainOf("deferred").CheckHealth().Returns(async _ =>
        {
            _records.Remove("deferred");
            await _states[First].SaveLastSeenAt("deferred", _time.Now, Concepts.EventSequences.EventSequenceId.Log);
            await _states[Second].SaveLastSeenAt("deferred", _time.Now, Concepts.EventSequences.EventSequenceId.Log);
        });
        await _removal.Sweep();

        // Pass 3: a period later, nothing holds it any more.
        _time.Now += TimeSpan.FromDays(8);
        _afterRepair = await _removal.Sweep();
    }

    [Fact] void should_not_remove_it_on_the_deferred_pass() => _deferred.ShouldEqual(0);
    [Fact] void should_remove_it_on_a_later_healthy_pass() => _afterRepair.ShouldEqual(1);
    [Fact] void should_remove_only_it() => _removed.ShouldContainOnly("deferred");

    protected override Task Seed()
    {
        var silo = Silo(11111);
        _lookupFails = true;
        Record("deferred", [Target(silo, "gone")]);
        return Observer("deferred", Old, Old);
    }
}
