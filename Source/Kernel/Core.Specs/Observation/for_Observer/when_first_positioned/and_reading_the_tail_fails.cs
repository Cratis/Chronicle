// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_reading_the_tail_fails : given.a_new_client_observer
{
    void Establish() => _eventSequence.GetTailSequenceNumber().Returns(
        _ => Task.FromException<EventSequenceNumber>(new InvalidOperationException("Unable to read the tail")),
        _ => Task.FromResult(EventSequenceNumber.Unavailable));

    Task Because() => Subscribe();

    [Fact] async Task should_subscribe() => (await _observer.IsSubscribed()).ShouldBeTrue();
    [Fact] void should_not_report_initial_positioning() => FirstPositions.ShouldBeEmpty();
    [Fact] void should_not_count_initial_positioning() => _measurements.SumOf(Counter).ShouldEqual(0);
    [Fact] void should_log_the_skipped_read_at_debug() =>
        _logs.StructuredDebug(nameof(ObserverLogMessages.InitialPositionTailReadSkipped)).Single()["ObserverId"].ShouldEqual(_observerId);
}
