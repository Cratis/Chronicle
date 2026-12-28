// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_rolling_back;

public class while_reading_is_retryable : given.a_receipted_unit_with_a_gated_append_result
{
    bool _overlappingRead;
    bool _afterRollback;

    protected override IEnumerable<ConcurrencyViolation> ConcurrencyViolations => [new("source", 42UL, 43UL)];

    async Task Because()
    {
        _overlappingRead = await RollbackDuringRead(() => _unitOfWork.IsRetryable);
        _afterRollback = _unitOfWork.IsRetryable;
    }

    [Fact] void should_not_retry_the_conflicted_append() => _overlappingRead.ShouldBeFalse();
    [Fact] void should_not_report_retryability_after_rollback() => _afterRollback.ShouldBeFalse();
}
