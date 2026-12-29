// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Fencing.for_Sink;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_joined_claim_reaches_capacity(ReplicaSetMongoDBFixture fixture) : given.a_capped_fenced_sink(fixture)
{
    const string Key = "direct";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_retry_a_rolled_back_join_but_not_repeat_a_committed_join(bool fillLastSlotAfterDuplicate)
    {
        DuplicateFirstClaimWrite? firstAttempt = null;
        await CreateSink("""{"type":"object","properties":{"count":{"type":"integer"},"children":{"type":"array","items":{"type":"string"}}}}""",
            wrapWrites: writes => fillLastSlotAfterDuplicate ? firstAttempt = new(writes) : writes);
        var initialCapacity = JoinedClaimChanges.Capacity - (fillLastSlotAfterDuplicate ? 1 : 0);
        await _models.InsertManyAsync([
            new BsonDocument { { "_id", Key }, { "count", 0 }, { WellKnownProperties.Claims, JoinedClaimChanges.Claims(initialCapacity) } },
            new BsonDocument { { "_id", "recovered-join" }, { "count", 1 }, { "children", new BsonArray() } },
            new BsonDocument { { "_id", "committed-join" }, { "count", 2 }, { "children", new BsonArray() } }]);

        if (firstAttempt is not null)
        {
            var first = await Deliver(1, 11, 10, SinkWriteMode.Always);
            firstAttempt.RejectionCode.ShouldEqual(11000);
            first.Outcome.ShouldEqual(SinkClaimOutcome.Stored);
            var recovered = await Read(Key);
            recovered["count"].ToInt32().ShouldEqual(11);
            recovered[WellKnownProperties.Claims].AsBsonArray.Count.ShouldEqual(JoinedClaimChanges.Capacity);
            (await Read("recovered-join"))["children"].AsBsonArray.Single().AsString.ShouldEqual("child");
        }

        var fallback = await Deliver(2, 12, 20, SinkWriteMode.OnlyWhenAdvancingWatermark);

        fallback.Outcome.ShouldEqual(SinkClaimOutcome.NotStored);
        fallback.WriteResult.FailedPartitions.ShouldBeEmpty();
        (await Read(Key))["count"].ToInt32().ShouldEqual(12);
        (await Read("committed-join"))["children"].AsBsonArray.Single().AsString.ShouldEqual("child");
    }

    Task<SinkClaimResult> Deliver(int joinValue, int directValue, ulong position, SinkWriteMode mode)
    {
        var changes = Changes(JoinedClaimChanges.AddingChildTo(joinValue), SettingCount(directValue).Changes.Single());
        changes.HasJoined().Returns(true);
        var claim = new SinkWriteClaim(new("model", "events"), "partition", position, null, SinkClaimedWrite.Main);
        return _sink.ApplyChangesWithClaim(Key, changes, position, mode, claim);
    }

    Task<BsonDocument> Read(string key) => _models.Find(new BsonDocument("_id", key)).SingleAsync();
}
