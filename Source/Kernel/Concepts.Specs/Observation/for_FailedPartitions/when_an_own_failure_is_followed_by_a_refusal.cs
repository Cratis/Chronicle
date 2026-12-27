// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Observation.for_FailedPartitions;

public class when_an_own_failure_is_followed_by_a_refusal : Specification
{
    [Theory]
    [InlineData(false, 10UL, 1, 2)]
    [InlineData(true, 11UL, 0, 1)]
    public void should_only_reset_the_budget_when_the_retry_advanced(bool coversRetryStart, ulong nextOwnFailure, int expectedAfterRefusal, int expectedAfterOwnFailure)
    {
        var failures = new FailedPartitions();
        failures.RegisterAttempt("partition", 10UL, ["first"], string.Empty, FailureKind.Handling);

        var failure = failures.RegisterAttempt("partition", 11UL, ["refused"], string.Empty, FailureKind.Handling, coversRetryStart, isRefusalOnly: true);
        failure.AttemptsInCurrentBudget.ShouldEqual(expectedAfterRefusal);

        failures.RegisterAttempt("partition", nextOwnFailure, ["failed again"], string.Empty, FailureKind.Handling);
        failure.AttemptsInCurrentBudget.ShouldEqual(expectedAfterOwnFailure);
    }
}
