// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

/// <summary>
/// The reminder for the next retry is gone, so the recovery of the next subscription has to start it.
/// </summary>
public class and_the_server_stops_after_an_older_retry_succeeded : for_Observer.given.a_partition_replay_of_a_failed_partition
{
    async Task Establish()
    {
        await ReportReplayFailure();
        await _observer.PartitionReplayed(Partition, 2UL, EventSequenceNumber.Unavailable, [], null, _replay);
        await _observer.FailedPartitionRecovered(Partition, 9UL, 9UL, retryStart: _retry.FromSequenceNumber, recoveryToken: _retry.RecoveryToken);
        await Crash();
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_start_the_retry_from_the_failure_the_replay_recorded() => _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(
        Arg.Is<RetryFailedPartitionRequest>(request => request.FromSequenceNumber == (EventSequenceNumber)3UL));
}
