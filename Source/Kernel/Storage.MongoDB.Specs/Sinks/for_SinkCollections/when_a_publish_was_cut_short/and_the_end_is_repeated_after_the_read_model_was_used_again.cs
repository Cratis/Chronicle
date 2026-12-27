// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The first use finishes the publish, and a later event is handled before the end is repeated. The repeated end must
/// not put anything in place of what is live by then.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_end_is_repeated_after_the_read_model_was_used_again(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;
    string? _later;

    [Fact] public void should_keep_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");
    [Fact] public void should_keep_what_a_later_event_wrote() => _later.ShouldEqual("later");

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override async Task Because()
    {
        var sink = SinkOfAServer();
        await sink.EnsureIndexes();
        await Write(LiveName, "later", "later-thing");
        await sink.EndReplay(Context);
        _live = await VersionIn(LiveName);
        _later = await VersionIn(LiveName, "later-thing");
    }
}
