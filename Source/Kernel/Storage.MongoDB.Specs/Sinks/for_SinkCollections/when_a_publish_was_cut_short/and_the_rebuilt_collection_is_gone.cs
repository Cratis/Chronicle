// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// Nothing is left to publish, so repeating the end puts back the collection this replay moved aside. The end knows its
/// exact name. It then fails, because that collection lacks what the observer would be moved past.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_rebuilt_collection_is_gone(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    Exception? _error;
    string? _live;

    [Fact] public void should_fail() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_put_back_the_collection_from_before_the_replay() => _live.ShouldEqual("before");
    [Fact] public void should_log_it_once() => LoggedLines().ShouldEqual(1);

    protected override async Task Establish()
    {
        await StopAfterMovingLiveAside();
        await Database.DropCollectionAsync(PromotingName);
    }

    protected override async Task Because()
    {
        _error = await Catch.Exception(() => CollectionsOfAServer().EndReplay(Context));
        _live = await VersionIn(LiveName);
    }
}
