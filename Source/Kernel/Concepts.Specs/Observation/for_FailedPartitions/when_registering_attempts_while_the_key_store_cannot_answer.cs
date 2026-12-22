// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Concepts.Observation.for_FailedPartitions;

public class when_registering_attempts_while_the_key_store_cannot_answer : Specification
{
    static readonly Key _partition = new("some-partition", Properties.ArrayIndexers.NoIndexers);

    FailedPartitions _failedPartitions;
    FailedPartition _failedPartition;

    void Establish()
    {
        _failedPartitions = new();
        _failedPartitions.RegisterAttempt(_partition, 42UL, ["first"], string.Empty, FailureKind.Handling);
        _failedPartitions.RegisterAttempt(_partition, 42UL, ["second"], string.Empty, FailureKind.ProtectedContentUnavailable);
    }

    void Because() => _failedPartition = _failedPartitions.RegisterAttempt(_partition, 42UL, ["third"], string.Empty, FailureKind.ProtectedContentUnavailable);

    [Fact] void should_spend_no_budget() => _failedPartition.AttemptsInCurrentBudget.ShouldEqual(0);
    [Fact] void should_keep_the_history() => _failedPartition.Attempts.Count().ShouldEqual(3);
}
