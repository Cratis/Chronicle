// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

/// <summary>
/// MongoDB Atlas Flex and shared tiers only accept a plain string or a regular expression as the name filter (#7364).
/// </summary>
public class and_the_deployment_refuses_operators_in_the_name_filter : given.a_sink_with_indexes
{
    BsonValue _name;

    void Establish()
    {
        var names = Substitute.For<IAsyncCursor<string>>();
        var database = Substitute.For<IMongoDatabase>();
        database.GetCollection<BsonDocument>(Arg.Any<string>(), Arg.Any<MongoCollectionSettings>()).Returns(_collection);
        database.ListCollectionNamesAsync(Arg.Any<ListCollectionNamesOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _name = call.Arg<ListCollectionNamesOptions>().Filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry))["name"];
                return Task.FromResult(names);
            });
        _indexCursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(false);
        _sink = new Sink(
            _readModel,
            _converter,
            new SinkCollections(_readModel, database),
            _changesetConverter,
            _expandoObjectConverter,
            Substitute.For<IReadModelChangeStreams>());
    }

    async Task Because() => await _sink.EnsureIndexes();

    [Fact] void should_look_for_the_read_model_with_a_regular_expression() => _name.ShouldEqual(new BsonRegularExpression("^(Something|replay-Something-promoting)$"));

    [Fact] void should_create_the_declared_index_and_the_marker_index() =>
        _indexManager.Received(2).CreateOneAsync(
            Arg.Any<CreateIndexModel<BsonDocument>>(),
            Arg.Any<CreateOneIndexOptions>(),
            Arg.Any<CancellationToken>());
}
