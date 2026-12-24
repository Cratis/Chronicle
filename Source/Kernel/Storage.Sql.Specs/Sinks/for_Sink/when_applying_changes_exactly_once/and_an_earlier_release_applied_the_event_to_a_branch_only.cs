// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

/// <summary>
/// An earlier release kept one position for every destination, so its position alone does not prove that the live document has the event.
/// </summary>
public class and_an_earlier_release_applied_the_event_to_a_branch_only : given.a_counter_written_by_an_earlier_release
{
    int _count;

    async Task Establish()
    {
        var branch = CreateSinkWritingTo($"{ContainerName}-branch");
        await Increment("issue-1", 10);
        await Increment("issue-3", 12);
        await Increment(branch, "issue-2", 11);
        await StorePositionsAsTheEarlierRelease();
    }

    async Task Because()
    {
        await Increment("issue-2", 11);
        _count = await StoredCount();
    }

    [Fact] void should_apply_the_event() => _count.ShouldEqual(3);
}
