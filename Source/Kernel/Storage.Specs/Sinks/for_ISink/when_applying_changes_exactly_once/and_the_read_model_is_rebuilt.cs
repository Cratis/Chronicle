// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// A rebuild folds the same events into an emptied read model, so what was applied before it must be forgotten.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_the_read_model_is_rebuilt<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    int _count;

    async Task Because()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);

        await _sink.PrepareInitialRun();

        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        _count = await StoredCount();
    }

    [Fact] public void should_apply_the_events_again() => _count.ShouldEqual(2);
}
