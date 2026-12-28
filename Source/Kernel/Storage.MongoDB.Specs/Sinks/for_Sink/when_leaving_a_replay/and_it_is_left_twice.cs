// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_leaving_a_replay;

/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_it_is_left_twice(MongoDBFixture fixture) : given.a_replay_covering_an_unreported_rejection(fixture)
{
    ulong[] _reported;

    async Task Because()
    {
        await _sink.LeaveReplay(Owner);
        await _sink.LeaveReplay(Owner);
        _reported = await DrainPositions();
    }

    [Fact] void should_report_the_rejected_live_event() => _reported.ShouldEqual([RejectedPosition]);
}
