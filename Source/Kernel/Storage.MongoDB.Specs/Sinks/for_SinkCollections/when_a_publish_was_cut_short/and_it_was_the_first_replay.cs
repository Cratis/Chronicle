// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// A first replay has no live collection to move aside. What it rebuilt is complete once it is claimed.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_it_was_the_first_replay(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;

    [Fact] public void should_make_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");

    protected override async Task Establish()
    {
        await Write(ReplayName, "replayed");
        await Database.RenameCollectionAsync(ReplayName, PromotingName);
    }

    protected override async Task Because()
    {
        await SinkOfAServer().EnsureIndexes();
        _live = await VersionIn(LiveName);
    }
}
