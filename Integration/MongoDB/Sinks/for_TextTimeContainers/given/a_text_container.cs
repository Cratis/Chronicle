// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.given;

/// <summary>
/// Base for the specs that pin which writes the server itself refuses in a container that holds times of day as text.
/// </summary>
/// <param name="fixture">The <see cref="ChronicleInProcessFixture"/> providing the MongoDB container.</param>
public class a_text_container(ChronicleInProcessFixture fixture) : Integration.given.a_mongo_client(fixture)
{
    public const string ContainerName = "things";
    public const string IndexName = "cratis_times_of_day_as_text";
    public const int ValidationFailed = 121;

    public static readonly BsonDocument Validator = new("$and", new BsonArray
    {
        new BsonDocument("__cratis_times_of_day", "text"),
        new BsonDocument("__cratis_times_of_day", new BsonDocument("$exists", false))
    });

    protected IMongoDatabase _database;

    protected static UpdateOptions HintAndBypass => new() { IsUpsert = true, Hint = IndexName, BypassDocumentValidation = true };

    protected static FilterDefinition<BsonDocument> WithId(string id) => new BsonDocument("_id", id);

    protected static UpdateDefinition<BsonDocument> SetAt(string value) => new BsonDocument("$set", new BsonDocument("at", value));

    protected IMongoCollection<BsonDocument> Container(string name = ContainerName) => _database.GetCollection<BsonDocument>(name);

    protected async Task CreateTextContainer(string name = ContainerName)
    {
        using var session = await _client.StartSessionAsync();
        session.StartTransaction();
        await _database.CreateCollectionAsync(session, name, new CreateCollectionOptions<BsonDocument> { Validator = Validator });
        await Container(name).Indexes.CreateOneAsync(
            session,
            new CreateIndexModel<BsonDocument>(
                new BsonDocument { { "_id", 1 }, { "__cratis_times_of_day", 1 } },
                new CreateIndexOptions { Name = IndexName }));
        await session.CommitTransactionAsync();
    }

    protected async Task<BsonValue> ValidatorOf(string name)
    {
        var options = new ListCollectionsOptions { Filter = new BsonDocument("name", name) };
        var collection = await (await _database.ListCollectionsAsync(options)).SingleAsync();
        return collection["options"].AsBsonDocument.GetValue("validator", BsonNull.Value);
    }

    protected async Task<IEnumerable<string>> IndexesOf(string name) =>
        (await (await Container(name).Indexes.ListAsync()).ToListAsync()).Select(_ => _["name"].AsString).ToArray();

    protected async Task<IEnumerable<BsonDocument>> DocumentsIn(string name = ContainerName) =>
        await Container(name).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();

    protected Task UpsertInBulk(string container, string id) =>
        Container(container).BulkWriteAsync(
            [new UpdateOneModel<BsonDocument>(WithId(id), SetAt("after")) { IsUpsert = true, Hint = IndexName }],
            new BulkWriteOptions { BypassDocumentValidation = true });

    void Establish() => _database = _client.GetDatabase($"chronicle_text_container_specs_{Guid.NewGuid():N}");

    async Task Destroy() => await _client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
}
