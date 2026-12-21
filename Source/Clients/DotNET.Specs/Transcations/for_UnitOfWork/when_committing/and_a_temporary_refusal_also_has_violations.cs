// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_committing;

public class and_a_temporary_refusal_also_has_violations : given.a_unit_of_work_with_two_events_for_different_event_source_ids_added_to_it
{
    protected override AppendManyResult GetAppendResult() => new()
    {
        CorrelationId = _correlationId,
        Errors = [AppendError.EventSourceIsBeingMerged],
        IsRetryable = true,
        RetryAfter = TimeSpan.FromSeconds(2)
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_not_suggest_a_retry(bool hasConstraintViolation)
    {
        var result = hasConstraintViolation
            ? _appendResult with { ConstraintViolations = [new(EventTypeId.Unknown, EventSequenceNumber.First, ConstraintType.Unknown, "unique", "already in use", [])] }
            : _appendResult with { ConcurrencyViolations = [new(_firstEventEventSourceId, 42UL, 43UL)] };
        _eventSequence.AppendMany(
            Arg.Any<IEnumerable<EventForEventSourceId>>(),
            Arg.Any<CorrelationId?>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<IDictionary<EventSourceId, ConcurrencyScope>>()).Returns(result);

        IUnitOfWork unitOfWork = _unitOfWork;
        await unitOfWork.Commit();

        unitOfWork.IsRetryable.ShouldBeFalse();
        unitOfWork.RetryAfter.ShouldBeNull();
    }
}
