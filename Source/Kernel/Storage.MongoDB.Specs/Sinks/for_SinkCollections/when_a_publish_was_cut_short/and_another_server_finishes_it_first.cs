// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// Another server can take a slow publish for one that was cut short, and finish it. The slow one then succeeds.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_server_finishes_it_first(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;
    string? _revert;
    Exception? _error;

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_have_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");
    [Fact] public void should_keep_the_collection_from_before_the_replay() => _revert.ShouldEqual("before");

    protected override async Task Establish()
    {
        await Write(LiveName, "before");
        await Write(ReplayName, "replayed");
    }

    protected override async Task Because()
    {
        LetAnotherServerPublishFirst();
        _error = await Catch.Exception(() => CollectionsOfAServer().EndReplay(Context));
        _live = await VersionIn(LiveName);
        _revert = await VersionIn(RevertName);
    }
}
