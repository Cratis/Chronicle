// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_an_event_was_held_back_while_preparing : given.an_observer_concluding_catch_up_behind_the_tail
{
    readonly List<EventSequenceNumber> _repairsFrom = [];
    bool _preparing;
    AppendedEvent[] _deliveredWhilePreparing;
    AppendedEvent[] _deliveredAfterConclusion;
    EventSequenceNumber[] _repairsAfterConclusion;

    void Establish()
    {
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_job)));
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(call =>
            {
                _repairsFrom.Add(call.Arg<CatchUpObserverPartitionRequest>().FromSequenceNumber);
                return Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New()));
            });
    }

    async Task Because()
    {
        await _observer.CatchUp();
        _preparing = await _observer.IsPreparingCatchup();
        var held = EventAt(11);
        _log.Add(held);
        await _observer.Handle("p", [held]);
        _deliveredWhilePreparing = [.. _delivered];

        _log.Add(EventAt(12));
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
        _deliveredAfterConclusion = [.. _delivered];
        _repairsAfterConclusion = [.. _repairsFrom];

        var later = EventAt(13);
        _log.Add(later);
        await _observer.Handle("p", [later]);
    }

    [Fact] void should_be_preparing() => _preparing.ShouldBeTrue();
    [Fact] void should_hold_the_event_back() => _deliveredWhilePreparing.ShouldBeEmpty();
    [Fact] void should_repair_it_when_catch_up_concludes() => _repairsAfterConclusion.ShouldEqual([(EventSequenceNumber)11UL]);
    [Fact] void should_not_deliver_it_in_a_handoff() => _deliveredAfterConclusion.ShouldBeEmpty();
    [Fact] void should_not_start_another_repair() => _repairsFrom.Count.ShouldEqual(1);
}
