// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

[Collection(MongoDBCollection.Name)]
public class and_every_silo_resumes_a_stopped_promotion_at_once(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    Exception? _error;
    string? _readModel;
    string? _reverted;

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_promote_the_replay() => _readModel.ShouldEqual("replayed");
    [Fact] public void should_keep_the_revert_collection() => _reverted.ShouldEqual("before");

    protected override async Task Establish()
    {
        await Database.RenameCollectionAsync(ContainerName, RevertName);
        await Database.GetCollection<BsonDocument>(PromotingName).InsertOneAsync(new BsonDocument { { "_id", "thing" }, { "version", "replayed" } });

        _error = await Catch.Exception(() => Task.WhenAll(
            FirstSilo.EndReplay(ContextRevertingTo(RevertName)),
            SecondSilo.EndReplay(ContextRevertingTo(RevertName))));

        _readModel = await VersionIn(ContainerName);
        _reverted = await VersionIn(RevertName);
    }
}
