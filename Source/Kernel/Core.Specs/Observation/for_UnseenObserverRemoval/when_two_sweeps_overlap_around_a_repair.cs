// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval;

public class when_two_sweeps_overlap_around_a_repair : given.an_unseen_observer_removal
{
    int _result;

    async Task Because()
    {
        // The observer is seen between the batch snapshot and the removal, which is what a repair on a wake does.
        _grains[new Concepts.Observation.ObserverKey("repairing", EventStore, First, Concepts.EventSequences.EventSequenceId.Log)].IsSubscribed().Returns(async _ =>
        {
            await _states[First].SaveLastSeenAt("repairing", _time.Now, Concepts.EventSequences.EventSequenceId.Log);
            return false;
        });
        _result = await _removal.Sweep();
    }

    [Fact] void should_not_remove_it() => _result.ShouldEqual(0);
    [Fact] void should_not_ask_the_remover() => _removeCalls.ShouldEqual(0);

    protected override Task Seed() => Observer("repairing", Old, Old);
}
