// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short;

/// <summary>
/// The format is looked up while the live collection is missing, before the rebuilt one is put in place.
/// </summary>
/// <param name="fixture">The <see cref="ReplicaSetMongoDBFixture"/>.</param>
[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_rebuilt_collection_holds_times_as_text(ReplicaSetMongoDBFixture fixture) : given.a_publish_cut_short(fixture)
{
    TimeOfDayFormat _before;
    TimeOfDayFormat _after;

    [Fact] public void should_take_the_missing_collection_for_one_of_dates() => _before.ShouldEqual(TimeOfDayFormat.Date);
    [Fact] public void should_find_text_once_it_is_live() => _after.ShouldEqual(TimeOfDayFormat.Text);

    protected override async Task Establish()
    {
        await TextTimeContainer.Create(Database, PromotingName);
        await Database.GetCollection<BsonDocument>(PromotingName).InsertOneAsync(
            new BsonDocument { { "_id", "thing" }, { "version", "replayed" } },
            new InsertOneOptions { BypassDocumentValidation = true });
    }

    protected override async Task Because()
    {
        var collections = CollectionsOfAServer();
        _before = await collections.ResolveFormat();
        await collections.FinishInterruptedPromotion();
        _after = await collections.ResolveFormat();
    }
}
