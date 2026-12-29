// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using LookupResult = Cratis.Monads.Result<Cratis.Chronicle.Concepts.Events.EventSequenceNumber, Cratis.Chronicle.EventSequences.GetSequenceNumberError>;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_the_waiting_event_cannot_be_looked_up_after_queue_removal : given.an_observer_settling_after_zero_work
{
    void Establish()
    {
        _queued = false;
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(Task.FromResult<LookupResult>(GetSequenceNumberError.StorageError));
    }

    Task Because() => _observer.CaughtUp(_jobId, 0UL);

    [Fact] async Task should_keep_the_backoff() => (await _observer.IsCatchUpBackedOff()).ShouldBeTrue();
    [Fact] async Task should_not_start_another_catch_up() =>
        await _jobsManager.DidNotReceive().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
}
