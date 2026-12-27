// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The live collection is still in place, so there is nothing to repair.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_live_collection_was_not_moved_aside(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;

    [Fact] public void should_leave_the_live_collection_alone() => _live.ShouldEqual("before");
    [Fact] public void should_not_log_a_repair() => LoggedLines().ShouldEqual(0);

    protected override Task Establish() => StopAfterClaiming();

    protected override async Task Because()
    {
        await SinkOfAServer().EnsureIndexes();
        _live = await VersionIn(LiveName);
    }
}
