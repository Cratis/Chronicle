// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// In a first replay the live collection is missing from the start, so another server can publish right after the claim.
/// The slow publish must see that the live collection is its own, and not move it aside.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_server_finishes_the_first_replay(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    string? _live;
    Exception? _error;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_have_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");
    [Fact] public void should_not_move_it_aside() => _collections.ShouldNotContain(RevertName);

    protected override Task Establish() => Write(ReplayName, "replayed");

    protected override async Task Because()
    {
        var claimed = false;
        BeforeCommand = command =>
        {
            if (!claimed)
            {
                claimed = IsRenameTo(command, PromotingName);
                return;
            }

            // The first command after the claim: the rebuilt collection is claimed, and nothing else has happened.
            BeforeCommand = _ => { };
            Database.RenameCollection(PromotingName, LiveName);
        };
        _error = await Catch.Exception(() => CollectionsOfAServer().EndReplay(Context));
        _live = await VersionIn(LiveName);
        _collections = await CollectionNames();
    }
}
