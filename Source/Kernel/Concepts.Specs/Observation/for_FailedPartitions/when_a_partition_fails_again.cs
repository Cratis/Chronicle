// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Observation.for_FailedPartitions;

public class when_a_partition_fails_again
{
    [Theory]
    [InlineData(4, false, 1, 1)]
    [InlineData(4, true, 4, 1)]
    [InlineData(2, true, 2, 1)]
    [InlineData(0, true, 0, 2)]
    public void should_only_advance_the_start_if_the_retry_covered_it(int failedAt, bool coversStart, int expectedStart, int expectedBudget)
    {
        var failures = new FailedPartitions();
        failures.RegisterAttempt("partition", 1UL, ["first failure"], string.Empty);
        var previous = failures.RegisterAttempt("partition", 3UL, ["another failure"], string.Empty).RetryStart;

        var failure = failures.RegisterAttempt("partition", new EventSequenceNumber((ulong)failedAt), ["latest failure"], string.Empty, coversRetryStart: coversStart);

        failure.EffectiveRetryStart.Value.ShouldEqual((ulong)expectedStart);
        failure.RetryStart!.Token.ShouldNotEqual(previous!.Token);
        failure.AttemptsInCurrentBudget.ShouldEqual(expectedBudget);
        failure.Attempts.Count().ShouldEqual(3);
    }
}
