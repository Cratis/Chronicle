// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_the_first_direct_upsert_is_a_duplicate(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    const string JoinedRow = "joined";

    DuplicateFirstClaimWrite _hook;
    SinkClaimResult _result;
    BsonDocument _joined;

    protected override MongoSinkHarness CreateHarness()
    {
        var harness = base.CreateHarness();
        harness.WrapWrites = writes => _hook = new(writes);
        return harness;
    }

    async Task Because()
    {
        await Rows.InsertManyAsync([
            new BsonDocument { { "_id", _key.Value.ToString() }, { "count", 0 } },
            new BsonDocument { { "_id", JoinedRow }, { "count", 1 }, { "children", new BsonArray() } }]);
        var claim = Claim();
        var changes = Changes(JoinedClaimChanges.AddingChildTo(1), ChangesetSettingCountTo(3).Changes.Single());
        _result = await _sink.ApplyChangesWithClaim(_key, changes, claim.SequenceNumber, SinkWriteMode.Always, claim);
        _joined = await Rows.Find(new BsonDocument("_id", JoinedRow)).SingleAsync();
    }

    [Fact] void should_recover_from_a_primary_key_rejection() => _hook.RejectionCode.ShouldEqual(11000);
    [Fact] void should_store_the_claim() => _result.Outcome.ShouldEqual(SinkClaimOutcome.Stored);
    [Fact] async Task should_set_the_direct_value() => (await CurrentCount()).ShouldEqual(3);
    [Fact] void should_have_added_the_child_once() => _joined["children"].AsBsonArray.Single().AsString.ShouldEqual("child");
}
