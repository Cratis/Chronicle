// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_reading_a_waiting_event_fails : given.a_reference_waiting_for_its_parent
{
    void Establish() => _readFails = true;

    [Fact]
    async Task should_not_read_it_again_on_an_unrelated_event()
    {
        await HandleEventFor("parent-key");
        await HandleEventFor("parent-key");

        _eventReads.ShouldEqual(1);
        (await _grain.GetFuturesWithReferences()).Count().ShouldEqual(1);
    }
}
