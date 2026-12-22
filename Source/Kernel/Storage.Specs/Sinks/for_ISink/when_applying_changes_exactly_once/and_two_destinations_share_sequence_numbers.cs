// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// A branch writes the same events of the same read model to a container of its own, so what was applied to one says nothing about the other.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_two_destinations_share_sequence_numbers<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    ISink _branch;
    int _count;
    int _branchCount;

    void Establish() => _branch = CreateSinkWritingTo($"{ContainerName}-branch");

    async Task Because()
    {
        await Increment("issue-1", 10);
        await Increment(_branch, "issue-1", 10);
        await Increment("issue-1", 10);
        await Increment(_branch, "issue-1", 10);
        _count = await StoredCount();
        _branchCount = await StoredCount(_branch);
    }

    [Fact] public void should_apply_the_event_once_to_the_first_destination() => _count.ShouldEqual(1);
    [Fact] public void should_apply_the_event_once_to_the_second_destination() => _branchCount.ShouldEqual(1);
}
