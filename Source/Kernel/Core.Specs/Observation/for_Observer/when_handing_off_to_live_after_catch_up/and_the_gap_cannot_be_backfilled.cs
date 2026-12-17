// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_gap_cannot_be_backfilled : given.an_observer_concluding_catch_up_behind_the_tail
{
    [Theory]
    [InlineData("admission refused")]
    [InlineData("oversized read")]
    [InlineData("incomplete read")]
    [InlineData("read failed")]
    public async Task should_route_without_skipping_any_undelivered_events(string failure)
    {
        _log.Add(EventAt(11));
        switch (failure)
        {
            case "admission refused":
                _admission.TryEnter().Returns(false);
                break;
            case "oversized read":
                _log.AddRange([EventAt(12), EventAt(13), EventAt(14), EventAt(15)]);
                break;
            case "incomplete read":
                _read = (_, _) => Task.FromResult<IEventCursor>(new when_waking_from_dormancy.given.ListEventCursor([]));
                break;
            case "read failed":
                _read = (_, _) => Task.FromException<IEventCursor>(new InvalidOperationException());
                break;
        }

        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();

        _delivered.ShouldBeEmpty();
        _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(11UL);
        await _jobsManager.Received().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Is<CatchUpObserverRequest>(_ => _.FromEventSequenceNumber == 11UL));
    }
}
