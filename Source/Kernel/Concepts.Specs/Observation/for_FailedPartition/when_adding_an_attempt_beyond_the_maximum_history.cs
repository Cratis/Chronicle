// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Observation.for_FailedPartition;

/// <summary>
/// A failed partition that keeps failing must not grow its attempt history without bound - that is how one
/// quarantined partition's document grew to several megabytes in production (Cratis/Chronicle#6257).
/// </summary>
public class when_adding_an_attempt_beyond_the_maximum_history : Specification
{
    const int MaxAttempts = 100;

    FailedPartition _failedPartition;

    void Establish()
    {
        _failedPartition = new();
        for (var sequenceNumber = 0; sequenceNumber < MaxAttempts; sequenceNumber++)
        {
            _failedPartition.AddAttempt(new() { SequenceNumber = (ulong)sequenceNumber });
        }
        _failedPartition.AttemptsBeforeBudgetReset = MaxAttempts;
    }

    void Because() => _failedPartition.AddAttempt(new() { SequenceNumber = MaxAttempts });

    [Fact] void should_keep_the_history_at_the_maximum() => _failedPartition.Attempts.Count().ShouldEqual(MaxAttempts);
    [Fact] void should_discard_the_oldest_attempt() => _failedPartition.Attempts.First().SequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] void should_keep_the_newest_attempt() => _failedPartition.LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)MaxAttempts);
    [Fact] void should_shift_the_budget_reset_point_with_the_discarded_attempt() => _failedPartition.AttemptsBeforeBudgetReset.ShouldEqual(MaxAttempts - 1);
}
