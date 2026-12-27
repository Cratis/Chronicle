// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_SinkCollections.when_ending_a_replay.and_the_replay_shadow_has_documents.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_SinkCollections.when_ending_a_replay;

[Collection(MongoDBCollection.Name)]
public class and_the_replay_shadow_has_documents(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : Integration.given.a_mongo_client(fixture)
    {
        const string ContainerName = "things";
        const string RevertName = "things-before-replay";

        public BsonValue PrimaryBefore;
        public BsonValue ShadowBefore;
        public BsonValue PrimaryAfter;
        public BsonValue RevertAfter;

        IMongoDatabase _database;
        SinkCollections _collections;
        ReplayContext _replay;

        async Task Establish()
        {
            _database = _client.GetDatabase($"chronicle_sink_specs_{Guid.NewGuid():N}");
            var readModel = new ReadModelDefinition(
                "thing",
                ContainerName,
                "Thing",
                ReadModelOwner.Client,
                ReadModelSource.Code,
                ReadModelObserverType.Projection,
                ReadModelObserverIdentifier.Unspecified,
                SinkDefinition.None,
                new Dictionary<ReadModelGeneration, JsonSchema>(),
                []);
            _collections = new SinkCollections(readModel, _database);
            _replay = new(new ReadModelType("thing", ReadModelGeneration.First), ContainerName, RevertName, DateTimeOffset.UtcNow);

            await _database.GetCollection<BsonDocument>(ContainerName).InsertOneAsync(new BsonDocument("_id", "before"));
            await _collections.BeginReplay(_replay);
            var shadow = _collections.GetCollection();
            await shadow.InsertOneAsync(new BsonDocument("_id", "replayed"));

            PrimaryBefore = await UuidOf(ContainerName);
            ShadowBefore = await UuidOf(shadow.CollectionNamespace.CollectionName);
        }

        async Task Because()
        {
            await _collections.EndReplay(_replay);
            PrimaryAfter = await UuidOf(ContainerName);
            RevertAfter = await UuidOf(RevertName);
        }

        async Task Destroy() => await _client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);

        async Task<BsonValue> UuidOf(string name)
        {
            var options = new ListCollectionsOptions { Filter = new BsonDocument("name", name) };
            var collection = await (await _database.ListCollectionsAsync(options)).SingleAsync();
            return collection["info"]["uuid"];
        }
    }

    [Fact] void should_keep_the_uuid_of_the_shadow_on_the_primary_collection() => Context.PrimaryAfter.ShouldEqual(Context.ShadowBefore);
    [Fact] void should_keep_the_uuid_of_the_old_primary_on_the_revert_collection() => Context.RevertAfter.ShouldEqual(Context.PrimaryBefore);
}
