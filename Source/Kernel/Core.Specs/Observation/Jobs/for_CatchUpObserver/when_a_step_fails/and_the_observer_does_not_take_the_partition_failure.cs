// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_a_step_fails;

public class and_the_observer_does_not_take_the_partition_failure : given.a_catch_up_observer_job
{
    Exception _error;
    TimeoutException _timeout;
    EventSequenceNumber _cursorBefore;

    void Establish()
    {
        _timeout = new TimeoutException("Response did not arrive on time");
        _stateStorage.State.LastHandledEventSequenceNumber = 3UL;
        _cursorBefore = _stateStorage.State.LastHandledEventSequenceNumber;
        _observer
            .PartitionFailedWithDeliveryFence(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>(), Arg.Any<PartitionFailureContext>())
            .Returns(Task.FromException(_timeout));
    }

    async Task Because()
    {
        await _job.Start(_request);
        var timedOut = JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
            new HandleEventsForPartitionResult(41ul)
            {
                TransientFailure = new(new("partition", Properties.ArrayIndexers.NoIndexers), 42ul, ["Response did not arrive on time"])
            },
            ["Response did not arrive on time"],
            string.Empty));
        _error = await Catch.Exception(() => _job.RecordStepForTesting(JobStepId.New(), timedOut));
    }

    [Fact] void should_still_fail_the_hook_with_the_timeout() => _error.ShouldBeSame(_timeout);
    [Fact] void should_not_record_the_progress_the_step_made() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldNotEqual((EventSequenceNumber)41UL);
    [Fact] void should_leave_the_cursor_unchanged() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual(_cursorBefore);
}
