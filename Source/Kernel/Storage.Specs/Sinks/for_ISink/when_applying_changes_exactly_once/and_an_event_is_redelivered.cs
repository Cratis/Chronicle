// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// An event delivered again after a restart must not be counted twice.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_an_event_is_redelivered<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    int _count;

    async Task Because()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);

        // A restart delivers the same slice again.
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        _count = await StoredCount();
    }

    [Fact] public void should_count_each_event_once() => _count.ShouldEqual(2);
}
