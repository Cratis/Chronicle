// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_committing;

public class and_a_late_enrollment_fails_during_an_append : given.a_unit_of_work_with_two_events_for_different_event_source_ids_added_to_it
{
    static readonly TimeSpan _gateTimeout = TimeSpan.FromSeconds(10);
    readonly TaskCompletionSource<AppendManyResult> _append = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _processingResult = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _enrollmentEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseEnrollment = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly InvalidOperationException _enrollmentFailure = new("late enrollment failed");
    Exception? _lateStagingError;

    void Establish()
    {
        _eventSequence.AppendMany(
            Arg.Any<IEnumerable<EventForEventSourceId>>(),
            Arg.Any<CorrelationId?>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<IDictionary<EventSourceId, ConcurrencyScope>>()).Returns(_ => _append.Task);

        var contributor = Substitute.For<IUnitOfWorkEnrollmentContributor>();
        contributor.GetRequiredScope(Arg.Any<UnitOfWorkEnrollment>()).Returns(ConcurrencyScope.NotSet);
        contributor.When(_ => _.Enrolled(Arg.Any<UnitOfWorkEnrollment>(), Arg.Any<ConcurrencyScope>())).Do(_ => FailEnrollmentWhenReleased());
        _unitOfWork.AddEnrollmentContributor(contributor);
    }

    async Task Because()
    {
        var result = new AppendManyResult
        {
            CorrelationId = _correlationId,
            SequenceNumbers = SignalResultProcessing(),
            Errors = [AppendError.EventSourceIsBeingMerged],
            IsRetryable = true,
            RetryAfter = TimeSpan.FromSeconds(2)
        };
        var commit = _unitOfWork.Commit();
        var staging = Task.Run(() => Catch.Exception(() => _unitOfWork.AddEvent(EventSequenceId.Log, "late", new object(), Causation.Unknown())));
        try
        {
            await _enrollmentEntered.Task.WaitAsync(_gateTimeout);
            _append.SetResult(result);
            await _processingResult.Task.WaitAsync(_gateTimeout);
        }
        finally
        {
            _releaseEnrollment.TrySetResult();
            _append.TrySetResult(result);
            await Task.WhenAll(commit, staging).WaitAsync(_gateTimeout);
        }
        _lateStagingError = await staging;
    }

    [Fact] void should_fail_the_late_staging_in_the_contributor() => _lateStagingError.ShouldEqual(_enrollmentFailure);
    [Fact] void should_still_be_retryable() => _unitOfWork.IsRetryable.ShouldBeTrue();
    [Fact] void should_still_report_the_suggested_delay() => _unitOfWork.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));

    void FailEnrollmentWhenReleased()
    {
        _enrollmentEntered.SetResult();
        _releaseEnrollment.Task.WaitAsync(_gateTimeout).GetAwaiter().GetResult();
        throw _enrollmentFailure;
    }

    IEnumerable<EventSequenceNumber> SignalResultProcessing()
    {
        _processingResult.TrySetResult();
        yield break;
    }
}
