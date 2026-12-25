// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.in_catchup;

public class and_reading_fails_after_a_handled_batch : given.a_performing_job_step
{
    Catch<JobStepResult> _result;

    void Establish()
    {
        _performState.EventObservationState = EventObservationState.Initial;
        _eventCursor.Current.Returns([CreateEvent(1UL, "module")]);
        var reads = 0;
        _eventCursor.MoveNext().Returns(_ => reads++ == 0 ? Task.FromResult(true) : Task.FromException<bool>(new InvalidOperationException("read failed")));
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_have_handled_the_batch() => _handledBatches.Single().SequenceNumbers.Single().ShouldEqual(new EventSequenceNumber(1));
    [Fact] void should_not_report_a_failed_partition() => _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name.StartsWith(nameof(IObserver.PartitionFailed), StringComparison.Ordinal)).ShouldEqual(0);
    [Fact] void should_record_only_the_handled_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(new EventSequenceNumber(1));
    [Fact] void should_fail_the_step() => _result.Match(result => result.TryGetError(out _), _ => false).ShouldBeTrue();
}
