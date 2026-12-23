// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_reading_a_waiting_event_fails : given.a_reference_waiting_for_its_parent
{
    void Establish() => _readFails = true;

    [Fact]
    async Task should_read_it_again_only_after_a_minute()
    {
        await HandleEventFor("parent-key");
        _time.Advance(TimeSpan.FromSeconds(59));
        await HandleEventFor("parent-key");
        _eventReads.ShouldEqual(1);

        _time.Advance(TimeSpan.FromSeconds(1));
        await HandleEventFor("parent-key");

        _eventReads.ShouldEqual(2);
        (await _grain.GetFuturesWithReferences()).Count().ShouldEqual(1);
    }
}
