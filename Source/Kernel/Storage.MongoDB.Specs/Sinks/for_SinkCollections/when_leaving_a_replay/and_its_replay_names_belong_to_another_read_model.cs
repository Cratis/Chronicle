// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_leaving_a_replay;

/// <summary>
/// A collection under the promotion name says nothing about a replay when the replay names belong to another read model; holding the observer for it would never end.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_its_replay_names_belong_to_another_read_model(MongoDBFixture fixture)
    : given.a_read_model_whose_replay_shadow_is_another_read_models_collection(fixture)
{
    [Fact]
    public async Task should_allow_leaving()
    {
        await Collections.GetCollection(Promoting).InsertOneAsync(Document("another"));

        (await Catch.Exception(Collections.EnsureReadModelIsInPlace)).ShouldBeNull();
    }
}
