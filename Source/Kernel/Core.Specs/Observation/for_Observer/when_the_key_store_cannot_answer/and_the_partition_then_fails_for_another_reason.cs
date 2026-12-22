// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_key_store_cannot_answer;

public class and_the_partition_then_fails_for_another_reason : given.an_observer_with_subscription
{
    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, MaxRetryAttempts = 2 };

    [Theory]
    [InlineData(FailureKind.Handling)]
    [InlineData(FailureKind.Timeout)]
    public async Task should_park_only_after_its_own_retry_limit(FailureKind kind)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Fail(FailureKind.ProtectedContentUnavailable);
        }

        await Fail(kind);
        var failure = _failedPartitionsState.Partitions.Single();
        failure.AttemptsInCurrentBudget.ShouldEqual(1);
        await Fail(kind);
        failure.IsQuarantined.ShouldBeFalse();
        await Fail(kind);
        failure.IsQuarantined.ShouldBeTrue();
    }

    Task Fail(FailureKind kind) => _observer.PartitionFailed("partition", 42UL, ["failed"], string.Empty, kind);
}
