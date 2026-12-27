// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// Creating an index creates a missing collection. Unless the publish is finished first, a restarted server puts an
/// empty live collection beside the rebuilt one, and every read returns nothing without an error.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_read_model_is_used_again(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;
    IReadOnlyList<string> _collections = [];
    List<BsonDocument> _indexes = [];

    [Fact] public void should_make_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");
    [Fact] public void should_leave_no_claimed_collection_behind() => _collections.ShouldNotContain(PromotingName);
    [Fact] public void should_keep_the_collection_from_before_the_replay() => _collections.ShouldContain(RevertName);
    [Fact] public void should_index_the_live_collection() => _indexes.Count.ShouldEqual(2);
    [Fact] public void should_log_it_once() => LoggedLines().ShouldEqual(1);

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override async Task Because()
    {
        await SinkOfAServer().EnsureIndexes();
        await SinkOfAServer().EnsureIndexes();
        _live = await VersionIn(LiveName);
        _collections = await CollectionNames();
        _indexes = await (await Database.GetCollection<BsonDocument>(LiveName).Indexes.ListAsync()).ToListAsync();
    }
}
