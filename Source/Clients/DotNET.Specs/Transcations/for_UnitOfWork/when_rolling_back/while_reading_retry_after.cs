// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_rolling_back;

public class while_reading_retry_after : given.a_receipted_unit_with_a_gated_append_result
{
    TimeSpan? _overlappingRead;
    TimeSpan? _afterRollback;

    async Task Because()
    {
        _overlappingRead = await RollbackDuringRead(() => _unitOfWork.RetryAfter);
        _afterRollback = _unitOfWork.RetryAfter;
    }

    [Fact] void should_report_the_refused_appends_delay() => _overlappingRead.ShouldEqual(TimeSpan.FromSeconds(2));
    [Fact] void should_not_report_a_delay_after_rollback() => _afterRollback.ShouldBeNull();
}
