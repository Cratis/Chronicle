// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

[Collection(MongoDBCollection.Name)]
public class and_another_silo_finishes_the_promotion_just_before_the_rename(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    readonly IGenerationContainerClaims _claims = Substitute.For<IGenerationContainerClaims>();
    Exception? _error;
    string? _readModel;
    string? _reverted;

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_promote_the_replay() => _readModel.ShouldEqual("replayed");
    [Fact] public void should_keep_the_revert_collection() => _reverted.ShouldEqual("before");

    /// <inheritdoc/>
    protected override IGenerationContainerClaims? FirstSiloClaims => _claims;

    protected override async Task Establish()
    {
        await Database.RenameCollectionAsync(ContainerName, RevertName);
        await Database.GetCollection<BsonDocument>(PromotingName).InsertOneAsync(new BsonDocument { { "_id", "thing" }, { "version", "replayed" } });

        // The claims of the target are the last thing looked up before the rename itself.
        _claims.For(PromotingName).Returns([]);
        _claims.For(ContainerName).Returns(async _ =>
        {
            await Database.RenameCollectionAsync(PromotingName, ContainerName);
            return (IReadOnlyCollection<GenerationContainerClaim>)[];
        });

        _error = await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));

        _readModel = await VersionIn(ContainerName);
        _reverted = await VersionIn(RevertName);
    }
}
