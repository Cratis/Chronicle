// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_committing;

public class and_the_append_is_temporarily_refused : given.a_unit_of_work_with_two_events_for_different_event_source_ids_added_to_it
{
    protected override AppendManyResult GetAppendResult() => new()
    {
        CorrelationId = _correlationId,
        Errors = [AppendError.EventSourceIsBeingMerged],
        IsRetryable = true,
        RetryAfter = TimeSpan.FromSeconds(2)
    };

    async Task Because() => await ((IUnitOfWork)_unitOfWork).Commit();

    [Fact] void should_be_retryable() => _unitOfWork.IsRetryable.ShouldBeTrue();
    [Fact] void should_report_the_suggested_delay() => _unitOfWork.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
}
