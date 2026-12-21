// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_committing;

public class and_a_late_enrollment_fails_after_a_temporary_refusal : given.a_unit_of_work_with_two_events_for_different_event_source_ids_added_to_it
{
    EventSourceId _lateSource;
    IUnitOfWorkEnrollmentContributor _contributor;
    Exception _enrollmentFailure;
    Exception _lateStagingError;

    protected override AppendManyResult GetAppendResult() => new()
    {
        CorrelationId = _correlationId,
        Errors = [AppendError.EventSourceIsBeingMerged],
        IsRetryable = true,
        RetryAfter = TimeSpan.FromSeconds(2)
    };

    void Establish()
    {
        _lateSource = EventSourceId.New();
        _enrollmentFailure = new InvalidOperationException("late enrollment failed");
        _contributor = Substitute.For<IUnitOfWorkEnrollmentContributor>();
        _contributor.GetRequiredScope(Arg.Any<UnitOfWorkEnrollment>()).Returns(new ConcurrencyScope(EventSequenceNumber.BeforeFirst, _lateSource));
        _contributor.When(_ => _.Enrolled(Arg.Any<UnitOfWorkEnrollment>(), Arg.Any<ConcurrencyScope>())).Do(_ => throw _enrollmentFailure);
        _unitOfWork.AddEnrollmentContributor(_contributor);
    }

    async Task Because()
    {
        await _unitOfWork.Commit();
        _lateStagingError = Catch.Exception(() => _unitOfWork.AddEvent(EventSequenceId.Log, _lateSource, new object(), Causation.Unknown()));
    }

    [Fact] void should_fail_the_late_staging_in_the_contributor() => _lateStagingError.ShouldEqual(_enrollmentFailure);
    [Fact] void should_still_be_retryable() => _unitOfWork.IsRetryable.ShouldBeTrue();
    [Fact] void should_still_report_the_suggested_delay() => _unitOfWork.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
}
