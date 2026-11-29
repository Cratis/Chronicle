// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Observation.for_FailedPartition;

/// <summary>
/// When a partition never has its retry budget reset, <see cref="FailedPartition.AttemptsBeforeBudgetReset"/> stays
/// zero and every attempt made counts against the current budget. The historical-attempt trim in
/// <see cref="FailedPartition.AddAttempt"/> must never discard any of these - trimming only ever removes attempts
/// at an index below <see cref="FailedPartition.AttemptsBeforeBudgetReset"/>, so with that at zero there is nothing
/// to discard, however many attempts accumulate (an admin-configured infinite retry budget, MaxRetryAttempts set to
/// zero, can accumulate many attempts this way).
/// </summary>
public class when_adding_many_attempts_within_the_same_budget : Specification
{
    const int MoreThanTheHistoricalCap = 120;

    FailedPartition _failedPartition;

    void Establish() => _failedPartition = new();

    void Because()
    {
        for (var sequenceNumber = 0; sequenceNumber < MoreThanTheHistoricalCap; sequenceNumber++)
        {
            _failedPartition.AddAttempt(new() { SequenceNumber = (ulong)sequenceNumber });
        }
    }

    [Fact] void should_keep_every_attempt() => _failedPartition.Attempts.Count().ShouldEqual(MoreThanTheHistoricalCap);
    [Fact] void should_not_move_the_budget_reset_point() => _failedPartition.AttemptsBeforeBudgetReset.ShouldEqual(0);
    [Fact] void should_count_every_attempt_in_the_current_budget() => _failedPartition.AttemptsInCurrentBudget.ShouldEqual(MoreThanTheHistoricalCap);
    [Fact] void should_keep_the_first_attempt_as_the_budgets_start() => _failedPartition.Attempts.Skip(_failedPartition.AttemptsBeforeBudgetReset).First().SequenceNumber.ShouldEqual((EventSequenceNumber)0UL);
}
