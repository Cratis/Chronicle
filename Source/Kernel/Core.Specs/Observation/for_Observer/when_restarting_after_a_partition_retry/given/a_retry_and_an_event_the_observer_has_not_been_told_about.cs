// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry.given;

/// <summary>
/// Event 42 failed for one partition. Event 43 of another partition is stored, but its live delivery never arrives.
/// </summary>
public class a_retry_and_an_event_the_observer_has_not_been_told_about : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    protected static readonly EventSequenceNumber _undelivered = 43UL;

    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        await PartitionHasFailedAt(42);
        _events.Append(_undelivered.Value, other_partition.Value.ToString()!);
    }

    protected async Task RetryAndRestart()
    {
        await Retry();
        await RestartAndCatchUp();
    }

    protected async Task RestartAndCatchUp()
    {
        await Crash();
        _jobsManager.ClearReceivedCalls();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        await RunStartedCatchUps();
    }
}
