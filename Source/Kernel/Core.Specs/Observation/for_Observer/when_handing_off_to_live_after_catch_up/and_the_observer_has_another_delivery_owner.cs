// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_observer_has_another_delivery_owner : given.an_observer_concluding_catch_up_behind_the_tail
{
    void Establish() => _log.Add(EventAt(11));

    [Theory]
    [InlineData("catching-up partition")]
    [InlineData("failed partition")]
    [InlineData("active fence")]
    public async Task should_leave_the_gap_to_existing_recovery(string owner)
    {
        switch (owner)
        {
            case "catching-up partition":
                _stateStorage.State.CatchingUpPartitions.Add("held");
                HasOutstandingJobs(new JobState
                {
                    Id = JobId.New(),
                    Status = JobStatus.Running,
                    Request = new CatchUpObserverPartitionRequest(_observerKey, ObserverType.Reactor, "held", 11UL, [event_type])
                });
                break;
            case "failed partition":
                await _observer.PartitionFailed("p", 11UL, ["failed"], string.Empty);
                break;
            case "active fence":
                _stateStorage.State = _stateStorage.State with
                {
                    DeliveryFences = [new("p", _clock.GetUtcNow().AddMinutes(1), [])]
                };
                await Crash();
                await _observer.RegisterCatchingUpPartitions(_job, null, []);
                break;
        }

        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();

        _delivered.ShouldBeEmpty();
        await _eventSequenceStorage.DidNotReceive().GetRange(
            Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), null, Arg.Any<IEnumerable<EventType>>(), null, Arg.Any<CancellationToken>());
    }
}
