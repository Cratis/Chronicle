// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.given;

/// <summary>
/// A <see cref="SinkCollections"/> over a substituted database that knows which containers exist and what they hold.
/// </summary>
public class sink_collections_over_a_substituted_database : Specification
{
    protected const string Primary = "things";
    protected const string Shadow = "replay-things";

    protected IMongoDatabase _database;
    protected SinkCollections _collections;
    protected IMongoCollection<BsonDocument> _shadow;
    protected Task? _holdNextLookup;
    protected readonly List<string> _lookups = [];
    readonly Dictionary<string, TimeOfDayFormat> _containers = [];

    protected virtual TimeOfDayFormat Requested => TimeOfDayFormat.Date;

    protected void Holds(string name, TimeOfDayFormat format) => _containers[name] = format;

    protected TimeOfDayFormat? FormatIn(string name) => _containers.TryGetValue(name, out var format) ? format : null;

    void Establish()
    {
        _database = Substitute.For<IMongoDatabase>();
        _database.ListCollectionsAsync(Arg.Any<ListCollectionsOptions>(), Arg.Any<CancellationToken>())
            .Returns(call => Lookup(NameIn(call.Arg<ListCollectionsOptions>().Filter)));
        _database.ListCollectionNamesAsync(Arg.Any<ListCollectionNamesOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var names = NamesIn(call.Arg<ListCollectionNamesOptions>().Filter);
                return Task.FromResult(CursorOf(_containers.Keys.Where(names.Contains).ToArray()));
            });
        _database.DropCollectionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _containers.Remove(call.Arg<string>());
                return Task.CompletedTask;
            });

        var session = Substitute.For<IClientSessionHandle>();
        _database.Client.StartSessionAsync(Arg.Any<ClientSessionOptions>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(session));
        session.WithTransactionAsync(Arg.Any<Func<IClientSessionHandle, CancellationToken, Task<bool>>>(), Arg.Any<TransactionOptions>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<IClientSessionHandle, CancellationToken, Task<bool>>>()(session, CancellationToken.None));
        _database.CreateCollectionAsync(session, Arg.Any<string>(), Arg.Any<CreateCollectionOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Holds(call.ArgAt<string>(1), TimeOfDayFormat.Text);
                return Task.CompletedTask;
            });

        CollectionFor(Primary);
        _shadow = CollectionFor(Shadow);

        var readModel = new ReadModelDefinition(
            "thing",
            Primary,
            "Thing",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>(),
            []);
        _collections = new SinkCollections(readModel, _database) { RequestedFormat = Requested };
    }

    static string NameIn(FilterDefinition<BsonDocument> filter) => NamesIn(filter)[0];

    static string[] NamesIn(FilterDefinition<BsonDocument> filter)
    {
        // The state of the read model is asked for together with the name of a promotion, which never runs here.
        var name = filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry))["name"];
        if (name.IsBsonRegularExpression) return [Primary];

        return name is BsonDocument several ? [.. several["$in"].AsBsonArray.Select(_ => _.AsString)] : [name.AsString];
    }

    static IAsyncCursor<T> CursorOf<T>(params T[] items)
    {
        var cursor = Substitute.For<IAsyncCursor<T>>();
        cursor.Current.Returns(items);
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        return cursor;
    }

    async Task<IAsyncCursor<BsonDocument>> Lookup(string name)
    {
        _lookups.Add(name);

        // The answer is taken before being held, as a server's would be.
        BsonDocument[] listed = FormatIn(name) switch
        {
            null => [],
            TimeOfDayFormat.Text => [new BsonDocument { { "name", name }, { "options", new BsonDocument("validator", TextTimeContainer.Validator) } }],
            _ => [new BsonDocument { { "name", name }, { "options", new BsonDocument() } }]
        };

        var hold = _holdNextLookup;
        _holdNextLookup = null;
        if (hold is not null) await hold;
        return CursorOf(listed);
    }

    IMongoCollection<BsonDocument> CollectionFor(string name)
    {
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.CollectionNamespace.Returns(new CollectionNamespace(new DatabaseNamespace("read-models"), name));
        collection.Indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(CursorOf(
            FormatIn(name) == TimeOfDayFormat.Text ? [new BsonDocument("name", TextTimeContainer.IndexName)] : Array.Empty<BsonDocument>())));
        _database.GetCollection<BsonDocument>(name, Arg.Any<MongoCollectionSettings>()).Returns(collection);
        return collection;
    }
}
