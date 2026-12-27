// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The read model is available while the new replay runs, instead of missing until it ends.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_new_replay_begins(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_make_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");
    [Fact] public void should_leave_no_claimed_collection_behind() => _collections.ShouldNotContain(PromotingName);

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override async Task Because()
    {
        await CollectionsOfAServer().BeginReplay(Context);
        _live = await VersionIn(LiveName);
        _collections = await CollectionNames();
    }
}
