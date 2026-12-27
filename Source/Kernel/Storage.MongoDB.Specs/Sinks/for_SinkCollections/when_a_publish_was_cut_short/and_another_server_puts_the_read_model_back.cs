// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The server that is publishing fails and puts the collection from before the replay back. A server that uses the read
/// model just then must not make the rebuilt collection live: the replay is not finished, and will be ended again.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_server_puts_the_read_model_back(MongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    static readonly TimeSpan _pauseBetweenTheRenames = TimeSpan.FromMilliseconds(500);

    readonly TaskCompletionSource _lookedForCollections = new(TaskCreationOptions.RunContinuationsAsynchronously);
    volatile bool _renamedToLive;
    Exception? _error;
    Exception? _errorOfTheOtherServer;
    string? _live;
    string? _replay;

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_not_disturb_the_other_server() => _errorOfTheOtherServer.ShouldBeNull();
    [Fact] public void should_leave_the_renames_to_the_other_server() => _renamedToLive.ShouldBeFalse();
    [Fact] public void should_have_the_collection_from_before_the_replay_live() => _live.ShouldEqual("before");
    [Fact] public void should_leave_the_rebuilt_collection_to_the_replay() => _replay.ShouldEqual("replayed");

    protected override Task Establish() => StopAfterMovingLiveAside();

    protected override async Task Because()
    {
        BeforeCommand = Observe;
        var use = Catch.Exception(SinkOfAServer().EnsureIndexes);
        await _lookedForCollections.Task;
        await Task.Delay(_pauseBetweenTheRenames);

        _errorOfTheOtherServer = await Catch.Exception(async () =>
        {
            await Database.RenameCollectionAsync(RevertName, LiveName);
            await Database.RenameCollectionAsync(PromotingName, ReplayName);
        });

        _error = await use;
        _live = await VersionIn(LiveName);
        _replay = await VersionIn(ReplayName);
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
