// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// A partition that failed and is retried arrives below what the document has seen, and must still be applied - once.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_a_failed_partition_is_retried_after_later_events<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    int _count;

    async Task Because()
    {
        // The partition of issue-1 failed at 5, so the events of the others overtook it.
        await Increment("issue-2", 20);
        await Increment("issue-3", 30);

        // Its retry arrives below what the document has seen, then the retry itself is delivered twice.
        await Increment("issue-1", 5);
        await Increment("issue-1", 5);
        await Increment("issue-1", 6);
        await Increment("issue-1", 6);
        _count = await StoredCount();
    }

    [Fact] public void should_apply_the_retried_events() => _count.ShouldEqual(4);
}
