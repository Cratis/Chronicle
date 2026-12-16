// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// When the observer is too busy to take the failed partition, the step says so in one short line instead of logging
/// the grain's status dump, and still hands the failure to the job.
/// </summary>
public class and_an_unexpected_exception_is_thrown_and_the_report_times_out : given.a_performing_job_step
{
    const string Secret = "planted-secret-token";
    Catch<JobStepResult> _result;

    void Establish()
    {
        _eventTypesStorage
            .GetFor(Arg.Any<IEnumerable<EventType>>())
            .Returns(Task.FromException<IEnumerable<EventTypeSchema>>(new InvalidOperationException("storage is down")));
        _observer
            .PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>())
            .Returns(Task.FromException(new TimeoutException($"Response did not arrive on time in 00:00:30 for message: Request [...]\nLast known status is IsExecuting: False, IsWaiting: True ... {Secret}")));
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact]
    void should_log_that_the_report_timed_out_briefly() =>
        WarningCapture.Warnings.Exists(warning =>
            warning.Event.Name == "PartitionFailedReportTimedOut" &&
            !warning.Message.Contains('\n') &&
            warning.Message.Length <= 240).ShouldBeTrue();

    [Fact]
    void should_not_log_the_exception_text_or_the_partition_key() =>
        WarningCapture.Warnings.TrueForAll(warning =>
            !warning.Message.Contains(Secret) &&
            !warning.Message.Contains("some-partition") &&
            warning.Fields.Values.All(value => value is not Exception)).ShouldBeTrue();

    [Fact]
    void should_not_log_the_report_failure_with_its_exception() =>
        WarningCapture.Warnings.Exists(warning => warning.Event.Name == "FailedReportingPartitionFailed").ShouldBeFalse();

    [Fact]
    void should_still_hand_the_failure_to_the_job()
    {
        _result.TryGetResult(out var stepResult).ShouldBeTrue();
        TransientTimeouts.TryGetTransientFailure(stepResult, new System.Text.Json.JsonSerializerOptions(), out _).ShouldBeTrue();
    }
}
