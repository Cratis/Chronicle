// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs.for_TransientTimeouts;

public class when_a_step_ran_out_of_attempts_and_the_observer_does_not_take_the_report : given.a_step_that_ended_with_a_timeout
{
    IObserver _observer;
    given.RecordingLogger _logger;
    Exception _error;
    TimeoutException _timeout;
    const string Secret = "planted-secret-token";

    void Establish()
    {
        _logger = new();
        _timeout = new TimeoutException($"Response did not arrive on time in 00:00:30 for message: Request [...]\nLast known status is IsExecuting: False, IsWaiting: True ... {Secret}");
        _observer = Substitute.For<IObserver>();
        _observer
            .PartitionFailedWithDeliveryFence(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>(), Arg.Any<PartitionFailureContext>())
            .Returns(Task.FromException(_timeout));
    }

    async Task Because() => _error = await Catch.Exception(() => TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(_observer, _timedOut, _options, _logger));

    [Fact] void should_rethrow_the_original_timeout() => _error.ShouldBeSame(_timeout);

    [Fact] void should_report_once() =>
        _observer.Received(1).PartitionFailedWithDeliveryFence(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>(), Arg.Any<PartitionFailureContext>());

    [Fact] void should_log_one_warning() =>
        _logger.Entries.Count(entry => entry.Level == LogLevel.Warning).ShouldEqual(1);

    [Fact] void should_not_log_the_exception() => _logger.Entries.All(entry => entry.Exception is null).ShouldBeTrue();

    [Fact] void should_log_a_single_line() =>
        _logger.Entries.All(entry => !entry.Message.Contains('\n') && !entry.Message.Contains("Last known status")).ShouldBeTrue();

    [Fact] void should_keep_the_message_short() => _logger.Entries.All(entry => entry.Message.Length <= 240).ShouldBeTrue();

    [Fact] void should_not_log_the_exception_text_or_the_partition_key() =>
        _logger.Entries.All(entry => !entry.Message.Contains(Secret) && !entry.Message.Contains(_partition.ToString()) && !entry.Message.Contains("some-partition")).ShouldBeTrue();
}
