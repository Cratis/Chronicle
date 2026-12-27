// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// Two servers that start together both find the unfinished publish. One of them finishes it, and neither fails.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_two_servers_use_the_read_model_at_once(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;
    Exception? _error;

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_make_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override async Task Because()
    {
        LetAnotherServerPublishFirst();
        _error = await Catch.Exception(SinkOfAServer().EnsureIndexes);
        _live = await VersionIn(LiveName);
    }
}
