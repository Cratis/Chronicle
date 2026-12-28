// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ending_a_replay;

/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_owner_leaves_it_afterwards(MongoDBFixture fixture) : given.a_replay_covering_an_unreported_rejection(fixture)
{
    ulong[] _reported;

    async Task Because()
    {
        await _sink.EndReplay(ReplayContext(), AnotherOwner);
        await _sink.LeaveReplay(Owner);
        _reported = await DrainPositions();
    }

    [Fact] void should_report_the_rejected_live_event_of_the_owner_that_left() => _reported.ShouldEqual([RejectedPosition]);
}
