// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeContainer;

public class when_creating : Specification
{
    IMongoDatabase _database;
    IClientSessionHandle _session;
    CreateCollectionOptions _options;
    CreateIndexModel<BsonDocument> _index;

    void Establish()
    {
        _database = Substitute.For<IMongoDatabase>();
        _session = Substitute.For<IClientSessionHandle>();
        _database.Client.StartSessionAsync(Arg.Any<ClientSessionOptions>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(_session));
        _session.WithTransactionAsync(Arg.Any<Func<IClientSessionHandle, CancellationToken, Task<bool>>>(), Arg.Any<TransactionOptions>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<IClientSessionHandle, CancellationToken, Task<bool>>>()(_session, CancellationToken.None));
        _database.CreateCollectionAsync(_session, "things", Arg.Any<CreateCollectionOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _options = call.Arg<CreateCollectionOptions>();
                return Task.CompletedTask;
            });
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.Indexes.CreateOneAsync(_session, Arg.Any<CreateIndexModel<BsonDocument>>(), Arg.Any<CreateOneIndexOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _index = call.Arg<CreateIndexModel<BsonDocument>>();
                return Task.FromResult(TextTimeContainer.IndexName);
            });
        _database.GetCollection<BsonDocument>("things", Arg.Any<MongoCollectionSettings>()).Returns(collection);
    }

    Task Because() => TextTimeContainer.Create(_database, "things");

    [Fact] void should_create_it_with_the_validator() => ((CreateCollectionOptions<BsonDocument>)_options).Validator.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry)).ShouldEqual(TextTimeContainer.Validator);
    [Fact] void should_create_the_reserved_index_in_the_same_transaction() => _index.Options.Name.ShouldEqual(TextTimeContainer.IndexName);
}
