// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Sinks;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StorageSinks = Cratis.Chronicle.Storage.Sinks.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_SinkFactory.given;

public class a_named_sql_sink_on_a_mongodb_kernel : Specification
{
    protected string _directory;
    string _reporting;
    ServiceProvider _services;
    protected StorageSinks _sinks;
    protected ReadModelDefinition _readModel;

    async Task Establish()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"chronicle-named-sink-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _reporting = new SqliteConnectionStringBuilder { DataSource = Path.Combine(_directory, "reporting.db"), Pooling = false }.ConnectionString;

        // The kernel keeps its events in MongoDB, so none of the SQL storage services are registered: the named sink has to bring its own.
        var options = new ChronicleOptions
        {
            Storage = new() { Type = StorageType.MongoDB, ConnectionDetails = "mongodb://localhost:27017" },
            Sinks = new()
            {
                Configurations = new Dictionary<string, SinkConfiguration>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Reporting"] = new() { Type = "SQL", ConnectionDetails = _reporting }
                }
            }
        };
        _readModel = new(
            "orders",
            "orders",
            "Orders",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            "orders",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB) { Name = "reporting" },
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"id":{"type":"string"},"total":{"type":"integer"}}}""") },
            []);

        var storage = Substitute.For<IStorage>();
        storage.GetEventStore("store").ReadModels.GetAll().Returns(Task.FromResult<IEnumerable<ReadModelDefinition>>([_readModel]));
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(Options.Create(options))
            .AddSingleton(storage)
            .BuildServiceProvider();
        var factory = new SinkFactory(_services, new ExpandoObjectConverter(new TypeFormats()));
        await factory.GetProvenance("store", "namespace", "reporting").CompleteInventory(false);
        _sinks = new StorageSinks("store", "namespace", new KnownInstancesOf<ISinkFactory>([factory]), new SinkConfigurations(Options.Create(options)));
    }

    async Task Destroy()
    {
        await _services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: the temporary directory is removed by the operating system otherwise.
        }
    }
}
