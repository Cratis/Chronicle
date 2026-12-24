// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed.given;

/// <summary>
/// A full replay of the partition is about to complete, and an event was held back while it ran.
/// </summary>
public class a_partition_only_a_replay_recovers : a_failure_without_a_position
{
    protected readonly RecordingObserverLogger _logs = new();

    protected override ILogger<Observer> CreateLogger() => _logs;

    void Establish() => EventSequenceHasNextEvent(_lastHandledEventSequenceNumber);

    protected void GivenObserver(ObserverType type, string failure)
    {
        _definitionStorage.State = _definitionStorage.State with { Type = type };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, EventSequenceNumber.Unavailable, [failure], string.Empty);
        _failedPartitionsStorage.State.Quarantine(_partition);
    }
}
