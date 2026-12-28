// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The server that publishes has moved the live collection aside when the rebuilt one goes away. It puts the live collection back
/// itself, and ending the replay again must not pass for a replay that wrote nothing.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_rebuilt_collection_goes_away_before_the_last_rename(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    Exception? _firstError;
    Exception? _secondError;
    string? _live;

    [Fact] public void should_fail() => _firstError.ShouldNotBeNull();
    [Fact] public void should_fail_again() => _secondError.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_keep_the_collection_from_before_the_replay() => _live.ShouldEqual("before");

    protected override async Task Establish()
    {
        await Write(LiveName, "before");
        await Write(ReplayName, "replayed");
        BeforeCommand = command =>
        {
            if (!IsRenameTo(command, LiveName)) return;
            BeforeCommand = _ => { };
            Database.DropCollection(PromotingName);
        };
    }

    protected override async Task Because()
    {
        var collections = CollectionsOfAServer();
        _firstError = await Catch.Exception(() => collections.EndReplay(Context));
        _secondError = await Catch.Exception(() => collections.EndReplay(Context));
        _live = await VersionIn(LiveName);
    }
}
