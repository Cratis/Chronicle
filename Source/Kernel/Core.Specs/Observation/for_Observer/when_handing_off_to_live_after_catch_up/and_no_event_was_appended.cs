// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_no_event_was_appended : given.an_observer_concluding_catch_up_behind_the_tail
{
    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_not_read_past_the_tail() => _eventSequenceStorage.DidNotReceive().GetRange(
        Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), null, Arg.Any<IEnumerable<EventType>>(), null, Arg.Any<CancellationToken>());
    [Fact] void should_not_start_another_job() => _jobsManager.DidNotReceive().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
}
