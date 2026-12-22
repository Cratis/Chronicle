// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

/// <summary>
/// The last event before a stop is the one most likely to be delivered again, and the document shows that it was applied.
/// </summary>
public class and_an_earlier_release_applied_the_event_last : given.a_counter_written_by_an_earlier_release
{
    int _count;

    async Task Establish()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        await StorePositionsAsTheEarlierRelease();
    }

    async Task Because()
    {
        await Increment("issue-2", 11);
        _count = await StoredCount();
    }

    [Fact] void should_not_apply_the_event_again() => _count.ShouldEqual(2);
}
