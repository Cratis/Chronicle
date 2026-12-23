// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_waiting_event_was_read_thirty_minutes_ago : given.a_reference_waiting_for_its_parent
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_read_it_again_even_if_the_pipeline_stayed_busy(bool readFails)
    {
        _readFails = readFails;
        await HandleEventFor("another-document");
        for (var minute = 0; minute < 29; minute++)
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            await HandleEventFor("another-document");
        }

        _eventReads.ShouldEqual(1);

        _time.Advance(TimeSpan.FromMinutes(1));
        await HandleEventFor("another-document");

        _eventReads.ShouldEqual(2);
    }
}
