// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// For a moment, a publish that is going on looks like one that was cut short. A server that uses the read model just then
/// leaves the renames to the server that is publishing.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_server_is_still_publishing(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    static readonly TimeSpan _pauseBetweenTheRenames = TimeSpan.FromMilliseconds(500);

    readonly TaskCompletionSource _lookedForCollections = new(TaskCreationOptions.RunContinuationsAsynchronously);
    volatile bool _renamedToLive;
    Exception? _error;
    Exception? _errorOfTheOtherServer;
    string? _live;

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_not_disturb_the_other_server() => _errorOfTheOtherServer.ShouldBeNull();
    [Fact] public void should_leave_the_renames_to_the_other_server() => _renamedToLive.ShouldBeFalse();
    [Fact] public void should_have_the_rebuilt_collection_live() => _live.ShouldEqual("replayed");

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override async Task Because()
    {
        BeforeCommand = Observe;
        var use = Catch.Exception(SinkOfAServer().EnsureIndexes);
        await _lookedForCollections.Task;
        await Task.Delay(_pauseBetweenTheRenames);

        _errorOfTheOtherServer = await Catch.Exception(async () =>
        {
            await Database.RenameCollectionAsync(PromotingName, LiveName);
        });

        _error = await use;
        _live = await VersionIn(LiveName);
    }

    void Observe(BsonDocument command)
    {
        if (command.Contains("listCollections"))
        {
            _lookedForCollections.TrySetResult();
        }

        if (IsRenameTo(command, LiveName))
        {
            _renamedToLive = true;
        }
    }
}
