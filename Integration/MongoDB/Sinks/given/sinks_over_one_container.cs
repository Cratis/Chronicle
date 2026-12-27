// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Diagnostics;
using Cratis.Chronicle.Storage.MongoDB;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using NSubstitute;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.given;

/// <summary>
/// Base for the specs where several sinks, as separate silos would have them, write one read model container.
/// </summary>
/// <param name="fixture">The <see cref="ChronicleInProcessFixture"/> providing the MongoDB container.</param>
public class sinks_over_one_container(ChronicleInProcessFixture fixture) : Integration.given.a_mongo_client(fixture)
{
    public const string ContainerName = "things";
    public const string Validator = "validator";

    protected IMongoDatabase _database;
    protected ReadModelDefinition _readModel;
    protected ReplayContext _replay;
    ServiceProvider _services;

    protected static Key KeyOf(string id) => new(id, ArrayIndexers.NoIndexers);

    protected static Changeset<AppendedEvent, ExpandoObject> ChangeAt(TimeOnly time)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["At"] = time;
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), null!, new ExpandoObject());
        changeset.ReplaceState(state, [new PropertyDifference("At", null, time)]);
        return changeset;
    }

    protected ISink CreateSink(TimeOfDayFormat format, Func<ISinkWrites, ISinkWrites>? decorate = null) =>
        new SinkFactory(_services, new TypeFormats()) { RequestedTimeOfDayFormat = format, DecorateWrites = decorate }
            .CreateFor("store", "namespace", _readModel);

    protected IMongoCollection<BsonDocument> Container(string name = ContainerName) => _database.GetCollection<BsonDocument>(name);

    protected async Task<IEnumerable<BsonDocument>> DocumentsIn(string name = ContainerName) =>
        await Container(name).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();

    protected async Task<bool> RefusesWritesFromOthers(string name)
    {
        var options = new ListCollectionsOptions { Filter = new BsonDocument("name", name) };
        var collection = await (await _database.ListCollectionsAsync(options)).SingleOrDefaultAsync();
        return collection?["options"].AsBsonDocument.Contains(Validator) == true;
    }

    protected async Task ReplayWith(ISink sink, string id, TimeOnly time)
    {
        await sink.BeginReplay(_replay);
        await sink.ApplyChanges(KeyOf(id), ChangeAt(time), 10UL);
        await sink.EndReplay(_replay);
    }

    void Establish()
    {
        _database = _client.GetDatabase($"chronicle_time_format_specs_{Guid.NewGuid():N}");
        var database = Substitute.For<IDatabase>();
        database.GetReadModelDatabase("store", "namespace").Returns(_database);
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore("store").ReadModels.GetAll().Returns(Task.FromResult<IEnumerable<ReadModelDefinition>>([]));
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(database)
            .AddSingleton(storage)
            .AddSingleton<IStorageAuthorizationDiagnostics, StorageAuthorizationDiagnostics>()
            .BuildServiceProvider();
        _readModel = new(
            "thing",
            ContainerName,
            "Thing",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromType<Thing>() },
            []);
        _replay = new(new ReadModelType("thing", ReadModelGeneration.First), ContainerName, "things-before-replay", DateTimeOffset.UtcNow);
    }

    async Task Destroy()
    {
        await _services.DisposeAsync();
        await _client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
    }

    public record Thing(string Id, TimeOnly At);
}
