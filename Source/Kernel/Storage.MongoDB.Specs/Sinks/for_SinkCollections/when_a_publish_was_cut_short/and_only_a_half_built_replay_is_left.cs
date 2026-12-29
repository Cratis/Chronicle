// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The replay collection is complete only when it has been claimed. Until then it never becomes the live collection.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_only_a_half_built_replay_is_left(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _liveAfterUse;
    string? _liveAfterBegin;

    [Fact] public void should_not_make_it_live_on_use() => _liveAfterUse.ShouldBeNull();
    [Fact] public void should_not_make_it_live_when_a_replay_begins() => _liveAfterBegin.ShouldBeNull();

    protected override async Task Establish()
    {
        await Write(RevertName, "before");
        await Write(ReplayName, "half-built");
    }

    protected override async Task Because()
    {
        await SinkOfAServer().EnsureIndexes();
        _liveAfterUse = await VersionIn(LiveName);
        await Database.DropCollectionAsync(LiveName);
        await CollectionsOfAServer().BeginReplay(Context);
        _liveAfterBegin = await VersionIn(LiveName);
    }
}
