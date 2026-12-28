// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_leaving_a_replay;

/// <summary>
/// Abandoning a replay is repeated until every silo has done it. Each attempt drains the sink, leaves the replay and gives back what it drained.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_it_is_abandoned_again(MongoDBFixture fixture) : given.a_replay_covering_an_unreported_rejection(fixture)
{
    ulong[] _reported;

    async Task Because()
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            FailedPartition[] failures = [.. await _sink.EndBulk(Owner)];
            await _sink.LeaveReplay(Owner);
            _sink.ReturnFailures(Owner, failures);
        }

        _reported = await DrainPositions();
    }

    [Fact] void should_still_report_the_rejected_live_event() => _reported.ShouldEqual([RejectedPosition]);
}
