// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The replay job ends the replay again after a restart. The replay collection is gone, but the publish is not finished.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_end_is_repeated(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;

    [Fact] public void should_make_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override async Task Because()
    {
        await CollectionsOfAServer().EndReplay(Context);
        _live = await VersionIn(LiveName);
    }
}
