// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery.given;

/// <summary>
/// The partition failed at 10 and later at 50, and the version that stored it did not record where to retry from.
/// </summary>
public class failures_from_an_earlier_version : an_observer_with_a_failed_partition
{
    protected readonly RecordingObserverLogger _logs = new();

    protected RetryFailedPartitionRequest _started => _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Last();
    protected IEnumerable<string> _warnings => _logs.Warnings.Where(message => message.Contains(Partition, StringComparison.Ordinal));

    protected override ILogger<Observer> CreateLogger() => _logs;

    void Establish() => _failure.Attempts = [new() { SequenceNumber = 10UL }, new() { SequenceNumber = 50UL }];

    protected void GivenObserver(ObserverType type) => _definitionStorage.State = _definitionStorage.State with { Type = type };
}
