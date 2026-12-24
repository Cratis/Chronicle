// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionEqualityComparer;

public class when_only_the_retry_start_changes : Specification
{
    bool _equal;

    void Because()
    {
        var token = Guid.NewGuid();
        var previous = new Concepts.Observation.FailedPartition { RetryStart = new(50UL, token) };
        var current = new Concepts.Observation.FailedPartition { Id = previous.Id, RetryStart = new(51UL, token) };
        _equal = FailedPartitionEqualityComparer.Instance.Equals(previous, current);
    }

    [Fact] void should_detect_the_change() => _equal.ShouldBeFalse();
}
