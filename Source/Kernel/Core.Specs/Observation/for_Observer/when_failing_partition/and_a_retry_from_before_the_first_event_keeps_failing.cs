// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_a_retry_from_before_the_first_event_keeps_failing : given.an_observer_with_subscription
{
    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, MaxRetryAttempts = 2 };

    async Task Because()
    {
        await _observer.PartitionFailed("A", 6UL, ["Confirmation failed"], string.Empty);
        await RetryAndFailAtSeven();
        await RetryAndFailAtSeven();
        await RetryAndFailAtSeven();
        await ReportAlerts();
    }

    [Fact]
    void should_start_recovery_from_the_recorded_lower_bound() =>
        _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(
            Arg.Is<RetryFailedPartitionRequest>(request => request.FromSequenceNumber == (EventSequenceNumber)6UL));

    [Fact]
    async Task should_quarantine_the_partition_when_the_retry_stops_advancing() =>
        await _observerAlerts.Received(1).Reconcile(Arg.Is<ObserverAlertSnapshot>(snapshot => snapshot.FailedPartitions.Single().IsQuarantined));

    async Task RetryAndFailAtSeven()
    {
        await _observer.TryStartRecoverJobForFailedPartition("A");
        var request = _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Last();
        await _observer.PartitionFailed("A", 7UL, ["Write failed"], string.Empty, FailureKind.Handling, null, null, new PartitionFailureContext
        {
            RecoveryToken = request.RecoveryToken
        });
    }
}
