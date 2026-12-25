// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_reports_again;

/// <summary>
/// The repeat arrives while the first report is still being handed over. Both callers wait for the same handover and see
/// it fail, and the next attempt hands over again.
/// </summary>
public class and_the_handover_in_progress_fails : given.an_observer_with_subscription
{
    static readonly JobId _job = JobId.New();
    readonly TaskCompletionSource<EventSequenceNumber> _tail = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _readsTail = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _tailReads;
    int _tailReadsBeforeNextAttempt;
    bool _repeatWaited;
    Exception? _firstError;
    Exception? _repeatError;
    Exception? _nextAttemptError;

    void Establish() => _eventSequence.GetTailSequenceNumber().Returns(_ =>
    {
        _tailReads++;
        _readsTail.TrySetResult();
        return _tailReads == 1 ? _tail.Task : Task.FromResult(EventSequenceNumber.Unavailable);
    });

    async Task Because()
    {
        // Without a scanned position the observer routes, which reads the tail, instead of handing over to live delivery.
        var first = _observer.CaughtUp(_job, 5UL, EventSequenceNumber.Unavailable);
        await _readsTail.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        var repeat = _observer.CaughtUp(_job, 5UL, EventSequenceNumber.Unavailable);
        _repeatWaited = !repeat.IsCompleted;

        _tail.SetException(new InvalidOperationException("Reading the tail failed"));
        _firstError = await Cratis.Specifications.Catch.Exception(() => first);
        _repeatError = await Cratis.Specifications.Catch.Exception(() => repeat);
        _tailReadsBeforeNextAttempt = _tailReads;
        _nextAttemptError = await Cratis.Specifications.Catch.Exception(() => _observer.CaughtUp(_job, 5UL, EventSequenceNumber.Unavailable));
    }

    [Fact] void should_keep_the_repeat_waiting() => _repeatWaited.ShouldBeTrue();
    [Fact] void should_fail_the_first_report() => _firstError.ShouldNotBeNull();
    [Fact] void should_fail_the_repeat() => _repeatError.ShouldNotBeNull();
    [Fact] void should_take_the_next_attempt() => _nextAttemptError.ShouldBeNull();
    [Fact] void should_route_again_for_the_next_attempt() => _tailReads.ShouldBeGreaterThan(_tailReadsBeforeNextAttempt);
}
