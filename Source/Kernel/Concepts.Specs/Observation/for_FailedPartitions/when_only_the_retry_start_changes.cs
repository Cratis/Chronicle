// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Observation.for_FailedPartitions;

public class when_only_the_retry_start_changes : Specification
{
    FailedPartitions _failures;
    FailedPartitionRetryStart _nextStart;
    FailedPartitions _changes;

    void Establish()
    {
        _failures = new();
        _failures.RegisterAttempt("partition", 1UL, ["failure"], string.Empty);
        _failures.MarkPersisted(_failures.GetChangesSincePersisted());
        _nextStart = new(2UL, Guid.NewGuid());
    }

    void Because()
    {
        _failures.Partitions.Single().RetryStart = _nextStart;
        _changes = _failures.GetChangesSincePersisted();
    }

    [Fact] void should_include_the_partition_with_its_new_start() => _changes.Partitions.Single().RetryStart.ShouldEqual(_nextStart);
}
