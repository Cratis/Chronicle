// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

/// <summary>
/// With one hold owned by a partition job and the other ownerless, the watchdog routes; routing keeps the owned hold. The other has no record of
/// where it has to continue, so it is recorded as failed before its hold is released (#5379, #7054).
/// </summary>
public class and_one_held_partition_has_no_job : given.an_observer_with_client_owned_subscription
{
    static readonly Key _ownedPartition = new("owned-partition", ArrayIndexers.NoIndexers);
    static readonly Key _ownerlessPartition = new("ownerless-partition", ArrayIndexers.NoIndexers);

    void Establish()
    {
        _connectedClientsGrain.IsConnected(_connectedClient.ConnectionId).Returns(Task.FromResult(true));
        _stateStorage.State.CatchingUpPartitions.Add(_ownedPartition);
        _stateStorage.State.CatchingUpPartitions.Add(_ownerlessPartition);
        HasOutstandingJobs(new JobState
        {
            Id = JobId.New(),
            Status = JobStatus.Running,
            Request = new CatchUpObserverPartitionRequest(_observerKey, ObserverType.Reactor, _ownedPartition, EventSequenceNumber.First, [])
        });
    }

    async Task Because()
    {
        await _observer.RunWatchdogAsync();
        await _observer.Handle(_ownerlessPartition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_keep_the_owned_hold() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_ownedPartition);
    [Fact] void should_release_the_ownerless_hold() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_ownerlessPartition);
    [Fact] void should_record_the_ownerless_partition_as_failed() => _failedPartitionsStorage.State.IsFailed(_ownerlessPartition).ShouldBeTrue();
    [Fact] void should_not_record_the_owned_partition_as_failed() => _failedPartitionsStorage.State.IsFailed(_ownedPartition).ShouldBeFalse();
    [Fact] void should_not_deliver_past_what_the_partition_still_waits_for() => _subscriber.DidNotReceive().OnNext(_ownerlessPartition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
}
