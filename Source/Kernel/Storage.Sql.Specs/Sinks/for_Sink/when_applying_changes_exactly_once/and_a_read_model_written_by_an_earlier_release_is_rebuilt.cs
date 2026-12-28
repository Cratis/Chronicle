// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

/// <summary>
/// A position left behind would hide events from the rebuilt documents if the earlier release is brought back.
/// </summary>
public class and_a_read_model_written_by_an_earlier_release_is_rebuilt : given.a_counter_written_by_an_earlier_release
{
    long _positions;

    async Task Establish()
    {
        await Increment("issue-1", 10);
        await StorePositionsAsTheEarlierRelease();
    }

    async Task Because()
    {
        await _sink.PrepareInitialRun();
        _positions = await CountPositionsOfTheEarlierRelease();
    }

    [Fact] void should_leave_no_position_of_the_earlier_release() => _positions.ShouldEqual(0L);
}
