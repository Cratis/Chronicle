// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// Without the context of the replay, a collection that looks like it was moved aside may belong to a read model that was
/// removed on purpose. It is not brought back.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_rebuilt_collection_is_gone_when_the_read_model_is_used_again(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;
    string? _revert;

    [Fact] public void should_not_bring_back_the_old_collection() => _live.ShouldBeNull();
    [Fact] public void should_leave_the_old_collection_alone() => _revert.ShouldEqual("before");

    protected override async Task Establish()
    {
        await StopAfterMovingLiveAside();
        await Database.DropCollectionAsync(PromotingName);
    }

    protected override async Task Because()
    {
        await SinkOfAServer().EnsureIndexes();
        _live = await VersionIn(LiveName);
        _revert = await VersionIn(RevertName);
    }
}
