// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// Rebuilding one destination forgets what was applied there, and nothing about the documents another destination still holds.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_another_destination_is_rebuilt<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    ISink _branch;
    int _count;
    int _branchCount;

    async Task Establish()
    {
        _branch = CreateSinkWritingTo($"{ContainerName}-branch");
        await Increment("issue-1", 10);
        await Increment(_branch, "issue-1", 10);
    }

    async Task Because()
    {
        await _branch.PrepareInitialRun();
        await Increment("issue-1", 10);
        await Increment(_branch, "issue-1", 10);
        _count = await StoredCount();
        _branchCount = await StoredCount(_branch);
    }

    [Fact] public void should_not_apply_the_event_again_to_the_other_destination() => _count.ShouldEqual(1);
    [Fact] public void should_apply_the_event_again_to_the_rebuilt_destination() => _branchCount.ShouldEqual(1);
}
