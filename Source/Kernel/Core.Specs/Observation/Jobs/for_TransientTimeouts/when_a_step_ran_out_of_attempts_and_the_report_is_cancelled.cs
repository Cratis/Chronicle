// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_TransientTimeouts;

public class when_a_step_ran_out_of_attempts_and_the_report_is_cancelled : given.a_step_that_ended_with_a_timeout
{
    IObserver _observer;
    given.RecordingLogger _logger;
    Exception _error;

    void Establish()
    {
        _logger = new();
        _observer = Substitute.For<IObserver>();
        _observer
            .PartitionFailedWithDeliveryFence(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>(), Arg.Any<PartitionFailureContext>())
            .Returns(Task.FromException(new OperationCanceledException()));
    }

    async Task Because() => _error = await Catch.Exception(() => TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(_observer, _timedOut, _options, _logger));

    [Fact] void should_pass_the_cancellation_through() => _error.ShouldBeOfExactType<OperationCanceledException>();
    [Fact] void should_not_log() => _logger.Entries.ShouldBeEmpty();
}
