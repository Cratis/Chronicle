// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// A silo that stops after moving the read model aside leaves only the claimed collection. Nothing can write the read model
/// while it is like that, so ending the replay again has to finish the promotion.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_an_earlier_promotion_stopped_between_the_renames(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    string? _readModel;
    string? _reverted;

    [Fact] public void should_promote_the_replay() => _readModel.ShouldEqual("replayed");
    [Fact] public void should_keep_the_revert_collection() => _reverted.ShouldEqual("before");

    protected override async Task Establish()
    {
        await Database.RenameCollectionAsync(ContainerName, RevertName);
        await Database.GetCollection<BsonDocument>(PromotingName).InsertOneAsync(new BsonDocument { { "_id", "thing" }, { "version", "replayed" } });

        await SecondSilo.EndReplay(ContextRevertingTo(RevertName));

        _readModel = await VersionIn(ContainerName);
        _reverted = await VersionIn(RevertName);
    }
}
