// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Observation.for_FailedPartition;

/// <summary>
/// A failed partition that keeps resetting its retry budget must not grow its historical attempt list without
/// bound - that is how one quarantined partition's document grew to several megabytes in production
/// (Cratis/Chronicle#6257). Only the historical portion - attempts made before the most recent budget reset,
/// at index less than <see cref="FailedPartition.AttemptsBeforeBudgetReset"/> - is ever discarded, so the
/// current budget's attempts, <see cref="FailedPartition.AttemptsInCurrentBudget"/>, and the attempt the
/// current budget started from - what GetRemainingRetryBudget reads as the first attempt at or after
/// AttemptsBeforeBudgetReset - are never disturbed by trimming.
/// </summary>
public class when_adding_an_attempt_beyond_the_maximum_history : Specification
{
    const int MaxRetainedHistoricalAttempts = 50;
    const int NewestSequenceNumber = MaxRetainedHistoricalAttempts + 3;

    FailedPartition _failedPartition;

    void Establish()
    {
        _failedPartition = new();

        for (var sequenceNumber = 0; sequenceNumber < MaxRetainedHistoricalAttempts; sequenceNumber++)
        {
            _failedPartition.AddAttempt(new() { SequenceNumber = (ulong)sequenceNumber });
        }
        _failedPartition.AttemptsBeforeBudgetReset = MaxRetainedHistoricalAttempts;

        for (var sequenceNumber = MaxRetainedHistoricalAttempts; sequenceNumber < MaxRetainedHistoricalAttempts + 3; sequenceNumber++)
        {
            _failedPartition.AddAttempt(new() { SequenceNumber = (ulong)sequenceNumber });
        }

        // Simulate the next retry budget reset (FailedPartitions.cs sets AttemptsBeforeBudgetReset to the current
        // attempt count whenever the budget resets), turning this episode's current-budget attempts into history.
        _failedPartition.AttemptsBeforeBudgetReset = _failedPartition.Attempts.Count();
    }

    void Because() => _failedPartition.AddAttempt(new() { SequenceNumber = NewestSequenceNumber });

    [Fact] void should_discard_only_the_oldest_historical_attempts() => _failedPartition.Attempts.First().SequenceNumber.ShouldEqual((EventSequenceNumber)3UL);
    [Fact] void should_keep_the_newest_attempt() => _failedPartition.LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)NewestSequenceNumber);
    [Fact] void should_shift_the_budget_reset_point_by_exactly_the_discarded_count() => _failedPartition.AttemptsBeforeBudgetReset.ShouldEqual(MaxRetainedHistoricalAttempts);
    [Fact] void should_count_only_the_attempt_since_the_reset_as_in_the_current_budget() => _failedPartition.AttemptsInCurrentBudget.ShouldEqual(1);
    [Fact] void should_keep_the_current_budgets_starting_attempt_intact() => _failedPartition.Attempts.Skip(_failedPartition.AttemptsBeforeBudgetReset).First().SequenceNumber.ShouldEqual((EventSequenceNumber)NewestSequenceNumber);
}
