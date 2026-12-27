// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// After a restart the replay is resumed before it is ended, which creates an empty replay collection. That must not pass for a
/// replay that wrote nothing.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_rebuilt_collection_is_gone_when_the_replay_is_resumed(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    Exception? _error;
    string? _live;

    [Fact] public void should_fail() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_put_back_the_collection_from_before_the_replay() => _live.ShouldEqual("before");

    protected override async Task Establish()
    {
        await StopAfterMovingLiveAside();
        await Database.DropCollectionAsync(PromotingName);
    }

    protected override async Task Because()
    {
        var sink = SinkOfAServer();
        await sink.ResumeReplay(Context);
        _error = await Catch.Exception(() => sink.EndReplay(Context));
        _live = await VersionIn(LiveName);
    }
}
