// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_run_changes_during_a_partition_handover : an_observer_with_its_jobs
{
    void Establish()
    {
        AllowReplay();
        _events.Append(42, partition.Value.ToString()!);
        ObserverHasMovedTo(42);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task should_hand_over_to_the_next_partition_job(bool completingReplay, bool hasQueuedReplay)
    {
        if (completingReplay)
        {
            await _observer.ReplayPartitionTo(partition, 42UL);
        }
        else
        {
            await _observer.RegisterCatchingUpPartitions([partition]);
        }

        if (hasQueuedReplay) await _observer.ReplayPartitionTo(partition, 43UL);
        _jobsManager.ClearReceivedCalls();
        ReadEventRanges(() =>
        {
            ReadEventRanges();
            _events.Append(43, partition.Value.ToString()!);
            _observer.SetSubscription(subscription with { InstallationId = SubscriptionInstallationId.New() });
            return Task.CompletedTask;
        });

        if (completingReplay)
        {
            await _observer.PartitionReplayed(partition, 42UL);
        }
        else
        {
            await _observer.PartitionCaughtUp(partition, 42UL);
        }

        if (hasQueuedReplay)
        {
            StartedRequests<ReplayObserverPartitionRequest>().ShouldContain(_ => _.Key == partition && _.ToSequenceNumber == 43UL && _.HeldBackFrom == 43UL);
        }
        else
        {
            StartedRequests<CatchUpObserverPartitionRequest>().ShouldContain(_ => _.Key == partition && _.FromSequenceNumber == 43UL);
        }
    }
}
