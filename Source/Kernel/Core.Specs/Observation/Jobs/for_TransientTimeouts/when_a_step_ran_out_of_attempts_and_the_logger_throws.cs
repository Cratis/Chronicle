// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_TransientTimeouts;

public class when_a_step_ran_out_of_attempts_and_the_logger_throws : given.a_step_that_ended_with_a_timeout
{
    IObserver _observer;
    TimeoutException _timeout;
    Exception _error;

    void Establish()
    {
        _timeout = new TimeoutException("Response did not arrive on time");
        _observer = Substitute.For<IObserver>();
        _observer
            .PartitionFailedWithDeliveryFence(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>(), Arg.Any<PartitionFailureContext>())
            .Returns(Task.FromException(_timeout));
    }

    async Task Because() => _error = await Catch.Exception(() => TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(_observer, _timedOut, _options, new given.ThrowingLogger()));

    [Fact] void should_let_the_original_timeout_escape() => _error.ShouldBeSame(_timeout);
}
