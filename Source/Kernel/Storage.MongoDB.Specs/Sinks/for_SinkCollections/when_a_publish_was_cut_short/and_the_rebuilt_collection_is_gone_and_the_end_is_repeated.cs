// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The replay job tries to end a replay several times. The first time puts the earlier collection back, after which nothing looks
/// wrong any more, but the replay still has no result.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_rebuilt_collection_is_gone_and_the_end_is_repeated(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    Exception? _error;
    string? _live;

    [Fact] public void should_fail_again() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_keep_the_collection_from_before_the_replay() => _live.ShouldEqual("before");

    protected override async Task Establish()
    {
        await StopAfterMovingLiveAside();
        await Database.DropCollectionAsync(PromotingName);
    }

    protected override async Task Because()
    {
        var collections = CollectionsOfAServer();
        await Catch.Exception(() => collections.EndReplay(Context));
        _error = await Catch.Exception(() => collections.EndReplay(Context));
        _live = await VersionIn(LiveName);
    }
}
