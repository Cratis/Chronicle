// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_cursor_ends_on_cancellation : given.a_performing_job_step
{
    readonly CancellationTokenSource _cancel = new();
    Catch<JobStepResult> _result;

    void Establish()
    {
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(first_event_sequence_number));
        _eventCursor.MoveNext().Returns(_ => Task.FromResult(true), async _ =>
        {
            await _cancel.CancelAsync();
            return false;
        });
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState, _cancel.Token);

    void Destroy() => _cancel.Dispose();

    [Fact] void should_cancel_with_a_partial_result() => _result.Match(result => result.TryGetError(out var error) && error.Cancelled && error.HasPartialResult, _ => false).ShouldBeTrue();
    [Fact] void should_keep_the_checkpoint() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(first_event_sequence_number);
}
