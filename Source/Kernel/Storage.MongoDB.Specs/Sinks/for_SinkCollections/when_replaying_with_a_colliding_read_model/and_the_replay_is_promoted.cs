// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_replaying_with_a_colliding_read_model;

[Collection(MongoDBCollection.Name)]
public class and_the_replay_is_promoted(MongoDBFixture fixture) : given.a_read_model_whose_replay_shadow_is_another_read_models_collection(fixture)
{
    [Fact]
    public async Task should_refuse_to_claim_or_swap_either_live_collection()
    {
        var error = await Catch.Exception(() => Collections.EndReplay(Context));

        error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
        (await VersionIn(Primary)).ShouldEqual("before");
        (await VersionIn(Victim)).ShouldEqual("victim");
        var names = await CollectionNames();
        names.ShouldNotContain(Promoting);
        names.ShouldNotContain(Revert);
    }
}
