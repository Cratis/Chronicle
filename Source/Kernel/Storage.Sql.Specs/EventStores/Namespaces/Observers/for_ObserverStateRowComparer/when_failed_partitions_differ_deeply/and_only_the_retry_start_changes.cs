// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateRowComparer.when_failed_partitions_differ_deeply;

public class and_only_the_retry_start_changes : Specification
{
    bool _equal;

    void Because()
    {
        var previous = ComparerRows.Create();
        var current = ComparerRows.Create();
        current.FailedPartitions = [current.FailedPartitions.Single() with { RetryStart = new(50UL, Guid.NewGuid()) }];
        _equal = ObserverStateRowComparer.Instance.Equals(previous, current);
    }

    [Fact] void should_detect_the_change() => _equal.ShouldBeFalse();
}
