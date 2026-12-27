// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Fencing.for_Sink;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_claimed_event_is_redelivered(ReplicaSetMongoDBFixture fixture) : given.a_capped_fenced_sink(fixture)
{
    SinkClaimResult _first;
    SinkClaimResult _second;
    BsonDocument _row;

    async Task Because()
    {
        await CreateSink("""{"type":"object","properties":{"count":{"type":"integer"}}}""");
        var claim = new SinkWriteClaim(new("model", "events"), "partition", 10, null, SinkClaimedWrite.Main);
        _first = await _sink.ApplyChangesWithClaim("key", SettingCount(1), 10, SinkWriteMode.Always, claim);
        _second = await _sink.ApplyChangesWithClaim("key", SettingCount(2), 10, SinkWriteMode.Always, claim);
        _row = await _models.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    }

    [Fact] void should_store_the_first_claim() => _first.Outcome.ShouldEqual(SinkClaimOutcome.Stored);
    [Fact] void should_recognize_the_committed_claim() => _second.Outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
    [Fact] void should_not_repeat_the_write() => _row["count"].ToInt32().ShouldEqual(1);
}
