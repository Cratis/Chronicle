// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Text.Json;
using Cratis.Arc;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;
using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.MongoDB;
using Cratis.Chronicle.Storage.MongoDB.Events.Constraints;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using OpenTelemetry;
using OpenTelemetry.Metrics;

namespace Cratis.Chronicle.Benchmarks.Storage.Hosts;

/// <summary>
/// Hosts a single-node MongoDB replica set and builds the real Chronicle MongoDB storage on it, with driver command
/// monitoring counting every command.
/// </summary>
internal sealed class MongoProviderHost : IStorageProviderHost, IShapeLoadHost, IShapeExplainHost
{
    const string Image = "mongo:8.2";
    const int Port = 27017;
    const string StartupCommand = "mongod --replSet rs0 --bind_ip_all & mongod_pid=$!; " +
        "until mongosh --quiet --eval 'db.adminCommand(\"ping\")' >/dev/null 2>&1; do kill -0 \"$mongod_pid\" 2>/dev/null || { echo 'mongod exited before it was ready.' >&2; exit 1; }; sleep 0.1; done; " +
        "mongosh --eval 'const result = rs.initiate({_id:\"rs0\",members:[{_id:0,host:\"localhost:27017\"}]}); " +
        "if (result.ok !== 1) { throw new Error(\"rs.initiate returned: \" + JSON.stringify(result)); }'; " +
        "tail -f /dev/null";
    static readonly Lazy<bool> _serialization = new(RegisterSerialization);
    readonly ConcurrentBag<EventStoreNamespaceDatabase> _namespaces = [];
    readonly MongoShapeCapture _shapeCapture = new();
    IContainer? _container;
    CountingClientManager _clientManager = null!;
    ServiceProvider? _services;
    MeterProvider? _meterProvider;
    string _connectionString = string.Empty;

    /// <inheritdoc/>
    public StorageProvider Provider => StorageProvider.Mongo;

    /// <inheritdoc/>
    public CommandCounter Counter { get; } = new();

    /// <inheritdoc/>
    public async Task Start()
    {
        _ = _serialization.Value;
        _container = new ContainerBuilder(Image)
            .WithEnvironment("GLIBC_TUNABLES", "glibc.pthread.rseq=1")
            .WithCommand("/bin/sh", "-c", StartupCommand)
            .WithPortBinding(Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(Port))
            .Build();
        await _container.StartAsync();
        _connectionString = $"mongodb://localhost:{_container.GetMappedPublicPort(Port)}/?directConnection=true";
        var enabled = StorageRunOptions.Current.MongoCommandMetrics;
        var telemetry = new Telemetry { MongoDBCommandMetrics = enabled };
        _services = new ServiceCollection()
            .AddChronicleMeters()
            .AddSingleton(Options.Create(new ChronicleOptions { Telemetry = telemetry }))
            .BuildServiceProvider();
        _meterProvider = Sdk.CreateMeterProviderBuilder()
            .AddMeter(WellKnown.MeterName)
            .AddView("*", new MetricStreamConfiguration { CardinalityLimit = telemetry.MetricSeriesLimit })
#pragma warning disable CA2000 // The provider owns the reader, which owns the exporter.
            .AddReader(new BaseExportingMetricReader(new SeriesCountExporter()))
#pragma warning restore CA2000
            .Build();
        _clientManager = new CountingClientManager(
            Counter,
            MongoDBClientSettingsPreparation.GetTelemetry(_services),
            StorageRunOptions.Current.Explain ? _shapeCapture.Record : null);
        _clientManager.GetClientFor(MongoClientSettings.FromConnectionString(_connectionString));
        await WaitForPrimary();
        await VerifyCommandMetrics(enabled);
    }

    /// <inheritdoc/>
    public IEventSequenceStorage CreateSequence() => Create(NewNamespace(), BenchmarkEvents.CreateEventTypes(), "bench-namespace").Storage;

    /// <inheritdoc/>
    public ShapeTarget CreateShapeSequence(string @namespace, IEventTypesStorage eventTypes)
    {
        var (storage, database) = Create(@namespace, eventTypes, @namespace);
        var collection = database.GetEventSequenceCollectionFor(EventSequenceId.Log).CollectionNamespace;
        return new(@namespace, $"{collection.DatabaseNamespace.DatabaseName}/{collection.CollectionName}", storage);
    }

    /// <inheritdoc/>
    public IShapeExplainSession OpenExplain(ShapeTarget target) => new MongoExplainSession(ShapeCollection(target), target, _shapeCapture);

    /// <inheritdoc/>
    public async Task<ShapeStorageSize> MeasureSize(ShapeTarget target)
    {
        var collection = ShapeCollection(target);
        PipelineDefinition<BsonDocument, BsonDocument> pipeline = new BsonDocument[]
        {
            new("$collStats", new BsonDocument("storageStats", new BsonDocument()))
        };
        using var cursor = await collection.AggregateAsync(pipeline, cancellationToken: RunBudget.Current.Token);
        var stats = (await cursor.SingleAsync(RunBudget.Current.Token))["storageStats"].AsBsonDocument;
        return new(stats["size"].ToInt64(), stats["totalIndexSize"].ToInt64(), "$collStats.storageStats (logical data size + index size)");
    }

    /// <inheritdoc/>
    public Task<(IUniqueConstraintsStorage Storage, UniqueConstraintDefinition Definition)> CreateConstraints()
    {
        var namespaceDatabase = CreateNamespaceDatabase(NewNamespace());
        var definition = new UniqueConstraintDefinition($"unique-{Guid.NewGuid():N}", [new UniqueConstraintEventDefinition(BenchmarkEvents.Selected.Id, ["value"])]);
        IUniqueConstraintsStorage storage = new UniqueConstraintsStorage(namespaceDatabase, EventSequenceId.Log, NullLogger<UniqueConstraintsStorage>.Instance);
        return Task.FromResult((storage, definition));
    }

    /// <inheritdoc/>
    public async Task<SettingsLedger> BuildLedger(StorageRunOptions options, LoadReading loadAtStart)
    {
        var admin = _clientManager.Client.GetDatabase("admin");
        var build = await admin.RunCommandAsync<BsonDocument>(new BsonDocument("buildInfo", 1));
        var defaults = await admin.RunCommandAsync<BsonDocument>(new BsonDocument("getDefaultRWConcern", 1));
        var config = await admin.RunCommandAsync<BsonDocument>(new BsonDocument("replSetGetConfig", 1));
        var writeConcern = defaults.GetValue("defaultWriteConcern", new BsonDocument()).AsBsonDocument;
        var concern = writeConcern.Contains("w") ? writeConcern["w"].ToString() : null;
        bool? journal = writeConcern.Contains("j") ? writeConcern["j"].ToBoolean() : null;
        var majorityJournal = config["config"].AsBsonDocument.GetValue("writeConcernMajorityJournalDefault", true).ToBoolean();
        var durability = new Dictionary<string, string>
        {
            ["defaultWriteConcern.w"] = concern ?? "majority (implicit)",
            ["defaultWriteConcern.j"] = journal?.ToString() ?? "server decides",
            ["writeConcernMajorityJournalDefault"] = majorityJournal.ToString()
        };
        var facts = new ServerFacts(
            new(Image, HostFacts.ImageDigest(Image), build["version"].AsString),
            new(durability, DurabilityClassifier.ForMongo(concern, journal, majorityJournal)),
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"MaxConnectionPoolSize={_clientManager.Client.Settings.MaxConnectionPoolSize} (driver setting in effect), MongoDBCommandMetrics={options.MongoCommandMetrics}"));
        return HostFacts.Ledger(StorageProvider.Mongo, options, loadAtStart, facts);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        while (_namespaces.TryTake(out var database)) database.Dispose();
        _clientManager?.Dispose();
        _meterProvider?.ForceFlush();
        _meterProvider?.Dispose();
        if (_services is not null) await _services.DisposeAsync();
        if (_container is not null) await _container.DisposeAsync();
    }

    static bool RegisterSerialization()
    {
        var services = new ServiceCollection();
        services.AddCratisArcCore();
        services.AddCratisMongoDB(configureMongoDB: mongoDB => mongoDB.WithCamelCaseNamingPolicy());
        BsonSerializer.RegisterSerializationProvider(new ConstraintDefinitionSerializationProvider());
        return true;
    }

    static string NewNamespace() => $"ns{Guid.NewGuid():N}";

    IMongoCollection<BsonDocument> ShapeCollection(ShapeTarget target)
    {
        var location = target.Location.Split('/');
        return _clientManager.Client.GetDatabase(location[0]).GetCollection<BsonDocument>(location[1]);
    }

    (IEventSequenceStorage Storage, EventStoreNamespaceDatabase Database) Create(string namespaceName, IEventTypesStorage eventTypes, string storageNamespace)
    {
        var namespaceDatabase = CreateNamespaceDatabase(namespaceName);
        var identities = BenchmarkEvents.CreateIdentities();
        var converter = new Json.ExpandoObjectConverter(new TypeFormats());
        var storage = new EventSequenceStorage(
            "bench-store",
            storageNamespace,
            EventSequenceId.Log,
            namespaceDatabase,
            new EventConverter("bench-store", storageNamespace, eventTypes, identities, converter),
            eventTypes,
            identities,
            converter,
            new JsonSerializerOptions(),
            NullLogger<EventSequenceStorage>.Instance);
        storage.EnsureIndexes().GetAwaiter().GetResult();
        return (storage, namespaceDatabase);
    }

    EventStoreNamespaceDatabase CreateNamespaceDatabase(string namespaceName)
    {
        var database = new EventStoreNamespaceDatabase("bench-store", namespaceName, _clientManager, Options.Create(new MongoDBOptions { Server = _connectionString, DirectConnection = true }));
        _namespaces.Add(database);
        return database;
    }

    async Task VerifyCommandMetrics(bool enabled)
    {
        var durationSamples = 0;
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, activeListener) =>
        {
            if (instrument.Meter.Name == WellKnown.MeterName && instrument.Name == MongoDBCommandTelemetry.CommandDuration)
            {
                activeListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((_, _, _, _) => Interlocked.Increment(ref durationSamples));
        listener.Start();
        await _clientManager.Client.GetDatabase("admin").RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));
        if (durationSamples != (enabled ? 1 : 0))
        {
            throw new InvalidOperationException("The MongoDB benchmark client did not record the expected number of command durations.");
        }
    }

    async Task WaitForPrimary()
    {
        var deadline = DateTime.UtcNow.AddSeconds(45);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var hello = await _clientManager.Client.GetDatabase("admin").RunCommandAsync<BsonDocument>(new BsonDocument("hello", 1));
                if (hello.GetValue("isWritablePrimary", false).ToBoolean()) return;
            }
            catch (MongoException)
            {
                // The node is still starting.
            }

            await Task.Delay(250);
        }

        throw new TimeoutException("MongoDB did not become primary within 45 seconds.");
    }

    sealed class SeriesCountExporter : BaseExporter<Metric>
    {
        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                var series = 0;
                foreach (ref readonly var point in metric.GetMetricPoints())
                {
                    series++;
                }
                Console.WriteLine($"{metric.Name}: {series} series");
            }
            return ExportResult.Success;
        }
    }
}
