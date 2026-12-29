// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// The documents of the rebuilt destination are gone, so its positions must not hide the event from it, whatever another destination applied.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_a_rebuilt_destination_receives_the_event_again<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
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
        await _branch.PrepareInitialRun();
    }

    async Task Because()
    {
        await Increment(_branch, "issue-1", 10);
        _count = await StoredCount();
        _branchCount = await StoredCount(_branch);
    }

    [Fact] public void should_apply_the_event_to_the_rebuilt_destination() => _branchCount.ShouldEqual(1);
    [Fact] public void should_leave_the_other_destination_as_it_was() => _count.ShouldEqual(1);
}
