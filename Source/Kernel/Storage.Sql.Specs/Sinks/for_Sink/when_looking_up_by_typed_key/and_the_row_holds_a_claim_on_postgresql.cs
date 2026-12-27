// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_row_holds_a_claim_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    /// <summary>The replay table is created with both the instant key column and the claim column.</summary>
    [Fact]
    public async Task should_keep_the_claim_and_the_value_when_a_replayed_event_is_delivered_again()
    {
        await Arrange("Europe/Oslo");
        await Apply(At(Winter), 1, Set("count", 1));
        var claim = new SinkWriteClaim(new("time-keys", "events"), "one", 2UL, null, SinkClaimedWrite.Main);

        var replay = new ReplayContext(new ReadModelType("time-keys", ReadModelGeneration.First), "time_keys", "time_keys-revert", DateTimeOffset.UtcNow);
        await _sink.BeginReplay(replay);
        var first = await Deliver(claim, 2);
        var second = await Deliver(claim, 3);
        await _sink.EndReplay(replay);

        first.Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        second.Outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
        (await _sink.HasClaim(KeyFor(At(Repeated)), claim)).ShouldBeTrue();
        (await Read(At(Repeated), "count")).ShouldEqual(2);
    }

    Task<SinkClaimResult> Deliver(SinkWriteClaim claim, int count) =>
        _sink.ApplyChangesWithClaim(KeyFor(At(Repeated)), new FixedChangeset([Set("count", count)]), claim.SequenceNumber, SinkWriteMode.Always, claim);
}
