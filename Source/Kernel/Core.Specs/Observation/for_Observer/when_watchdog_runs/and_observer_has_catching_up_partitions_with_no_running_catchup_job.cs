// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_observer_has_catching_up_partitions_with_no_running_catchup_job : given.an_observer_with_client_owned_subscription
{
    static readonly Key _partition = new("some-partition", ArrayIndexers.NoIndexers);

    void Establish()
    {
        _connectedClientsGrain.IsConnected(_connectedClient.ConnectionId).Returns(Task.FromResult(true));

        _stateStorage.State.CatchingUpPartitions.Add(_partition);

        _jobsManager
            .GetJobsOfType<ICatchUpObserver, CatchUpObserverRequest>()
            .Returns(Task.FromResult<IImmutableList<JobState>>(ImmutableList<JobState>.Empty));
    }

    async Task Because()
    {
        await _observer.RunWatchdogAsync();
        await _observer.Handle(_partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_clear_catching_up_partitions() => _stateStorage.State.CatchingUpPartitions.ShouldBeEmpty();
    [Fact] void should_record_the_partition_as_failed() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeTrue();

    [Fact] void should_be_in_active_state() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_not_deliver_past_what_the_partition_still_waits_for() => _subscriber.DidNotReceive().OnNext(_partition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
}
