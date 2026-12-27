// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_other_partition_was_in_flight : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    async Task Establish()
    {
        _events.Append(44, partition.Value.ToString()!);
        _stateStorage.State.InFlightPartitions.Add(other_partition);
        await Retry();
    }

    async Task Because()
    {
        await Crash();
        _jobsManager.ClearReceivedCalls();
        await Resubscribe();
        await RunStartedCatchUps();
    }

    [Fact] void should_recover_the_in_flight_partition() => StartedRequests<CatchUpObserverPartitionRequest>().ShouldContain(_ => _.Key == other_partition);
    [Fact] void should_handle_the_in_flight_event() => _receivedByHealthyClient.ShouldContain(_undelivered);
}
