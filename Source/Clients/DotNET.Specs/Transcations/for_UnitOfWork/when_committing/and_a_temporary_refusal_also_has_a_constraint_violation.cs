// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_committing;

public class and_a_temporary_refusal_also_has_a_constraint_violation : given.a_unit_of_work_with_two_events_for_different_event_source_ids_added_to_it
{
    protected override AppendManyResult GetAppendResult() => new()
    {
        CorrelationId = _correlationId,
        Errors = [AppendError.EventSourceIsBeingMerged],
        ConstraintViolations = [new(EventTypeId.Unknown, EventSequenceNumber.First, ConstraintType.Unknown, "unique", "already in use", [])],
        IsRetryable = true,
        RetryAfter = TimeSpan.FromSeconds(2)
    };

    async Task Because() => await _unitOfWork.Commit();

    [Fact] void should_not_be_retryable() => _unitOfWork.IsRetryable.ShouldBeFalse();
    [Fact] void should_not_report_a_retry_delay() => _unitOfWork.RetryAfter.ShouldBeNull();
}
