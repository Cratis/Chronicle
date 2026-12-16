// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Arc.MongoDB;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage;
using Cratis.Choreography.Storage.MongoDB.Serialization;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Events;
using Orleans.Providers.MongoDB.Utils;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

[Collection(MongoDBCollection.Name)]
public class when_running_commands(MongoDBFixture fixture) : Specification
{
    [Fact]
    async Task should_attribute_a_slow_command_to_the_calling_grain_type()
    {
        using var meter = new Meter(nameof(should_attribute_a_slow_command_to_the_calling_grain_type));
        var logger = new RecordingLogger();
        var telemetry = new MongoDBCommandTelemetry(meter, new ManualTime(), logger, TimeSpan.FromTicks(1));
        var settings = MongoClientSettings.FromConnectionString(fixture.ConnectionString);
        using var client = new MongoClient(MongoDBClientSettingsPreparation.Prepare(settings, "telemetry-spec", telemetry));
        var database = client.GetDatabase(MongoDBSpecDatabaseNames.New());

        using (CallingGrain.Enter("IObserver"))
        {
            await database.GetCollection<BsonDocument>(WellKnownCollectionNames.Administrators).Find(new BsonDocument()).ToListAsync();
        }

        await database.GetCollection<BsonDocument>(WellKnownCollectionNames.EventStores).Find(new BsonDocument()).ToListAsync();

        var findWarnings = logger.Warnings.Where(entry => Equals(entry.Values["Command"], "find"))
            .ToDictionary(entry => (string)entry.Values["CollectionClass"]!, entry => entry.Values["GrainType"]);
        findWarnings[WellKnownCollectionNames.Administrators].ShouldEqual("IObserver");
        findWarnings[WellKnownCollectionNames.EventStores].ShouldEqual(CallingGrain.None);
    }

    [Fact]
    async Task should_record_one_find_with_the_storage_owned_collection_class_only()
    {
        using var meter = new Meter(nameof(should_record_one_find_with_the_storage_owned_collection_class_only));
        using var measurements = new TelemetryMeasurements(meter);
        var settings = MongoClientSettings.FromConnectionString(fixture.ConnectionString);
        using var client = new MongoClient(MongoDBClientSettingsPreparation.Prepare(settings, "telemetry-spec", new(meter, TimeProvider.System)));
        var name = MongoDBSpecDatabaseNames.New();
        var database = client.GetDatabase(name);
        await database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));
        var manager = Substitute.For<IMongoDBClientManager>();
        manager.GetClientFor(Arg.Any<MongoClientSettings>()).Returns(client);
        var namespaceDatabase = new EventStoreNamespaceDatabase("store", "namespace", manager, Options.Create(new MongoDBOptions { Server = fixture.ConnectionString }));
        var sequence = namespaceDatabase.GetEventSequenceCollectionAsBsonFor("private-sequence");
        var readModel = new ReadModelDefinition(
            "model",
            "private-model",
            "Model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>(),
            []);
        _ = new SinkCollections(readModel, database);
        (IMongoCollection<BsonDocument> Collection, string Class)[] cases =
        [
            (database.GetCollection<BsonDocument>(WellKnownCollectionNames.Administrators), WellKnownCollectionNames.Administrators),
            (sequence, "event-sequence"),
            (database.GetCollection<BsonDocument>("private-model"), "read-model"),
            (database.GetCollection<BsonDocument>("private-collection"), "other")
        ];

        foreach (var (collection, classification) in cases)
        {
            measurements.Clear();
            await collection.Find(new BsonDocument("filter", "private-filter-value")).ToListAsync();
            var tags = measurements.For(MongoDBCommandTelemetry.CommandDuration).Single().Tags;
            tags.Count.ShouldEqual(2);
            tags[MongoDBCommandTelemetry.CommandTag].ShouldEqual("find");
            tags[MongoDBCommandTelemetry.CollectionTag].ShouldEqual(classification);
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    async Task should_only_publish_driver_completions_when_enabled_with_a_meter(bool enabled, bool withMeter)
    {
        var services = new ServiceCollection().AddSingleton(Options.Create(new ChronicleOptions
        {
            Telemetry = new Telemetry { MongoDBCommandMetrics = enabled }
        }));
        if (withMeter)
        {
            services.AddChronicleMeters();
        }
        await using var provider = services.BuildServiceProvider();
        var meter = provider.GetKeyedService<IMeter<MongoDBCommandTelemetry>>(WellKnown.MeterName)?.ActualMeter;
        using var unusedMeter = new Meter(nameof(when_running_commands));
        using var measurements = new TelemetryMeasurements(meter ?? unusedMeter);
        var observer = new PingObserver(measurements);
        var settings = MongoClientSettings.FromConnectionString(fixture.ConnectionString);
        settings.ClusterConfigurator = observer.Subscribe;
        var telemetry = MongoDBClientSettingsPreparation.GetTelemetry(provider);
        using var client = new MongoClient(MongoDBClientSettingsPreparation.Prepare(settings, "telemetry-spec", telemetry));
        var database = client.GetDatabase(MongoDBSpecDatabaseNames.New());
        var active = enabled && withMeter;

        var result = await database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));
        result["ok"].ToDouble().ShouldEqual(1d);
        observer.Completions.ShouldEqual(1);
        observer.NewSamplesAtCompletion.ShouldEqual(0);
        (measurements.For(MongoDBCommandTelemetry.CommandDuration).Length > 0).ShouldEqual(active);
        (measurements.For(MongoDBCommandTelemetry.PoolWait).Length > 0).ShouldEqual(active);

        measurements.Clear();
        var error = await Record.ExceptionAsync(() => database.RunCommandAsync<BsonDocument>(new BsonDocument("private-command", 1)));
        error.ShouldBeOfExactType<MongoCommandException>();
        var durations = measurements.For(MongoDBCommandTelemetry.CommandDuration);
        var failures = measurements.For(MongoDBCommandTelemetry.CommandFailures);
        var expectedSamples = active ? 1 : 0;
        durations.Length.ShouldEqual(expectedSamples);
        failures.Length.ShouldEqual(expectedSamples);
        if (active)
        {
            var tags = failures.Single().Tags;
            tags.Count.ShouldEqual(2);
            tags[MongoDBCommandTelemetry.CommandTag].ShouldEqual("other");
            tags[MongoDBCommandTelemetry.CollectionTag].ShouldEqual("other");
            measurements.RefreshGauges();
            measurements.For(MongoDBCommandTelemetry.TrackedCommands).Single().Value.ShouldEqual(0d);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_record_once_per_command_when_kernel_jobs_and_orleans_share_a_server(bool jobsFirst)
    {
        var factory = Substitute.For<IMongoDBClientFactory, IMongoDBOwnedClientFactory>();
        factory.Create(Arg.Any<MongoClientSettings>()).Returns(call => new MongoClient(call.Arg<MongoClientSettings>()));
        ((IMongoDBOwnedClientFactory)factory).CreateOwned(Arg.Any<MongoClientSettings>()).Returns(call => new MongoClient(call.Arg<MongoClientSettings>()));
        using var host = new HostBuilder()
            .UseOrleans((context, silo) =>
            {
                silo.UseLocalhostClustering();
                new ChronicleBuilder(silo, silo.Services, context.Configuration).WithMongoDB(fixture.ConnectionString);
                silo.Services.AddSingleton(factory);
                silo.Services.AddSingleton(Substitute.For<IJobTypes>());
                silo.Services.AddSingleton(Substitute.For<ICustomSerializers>());
                silo.Services.AddChronicleMeters();
                silo.Services.AddSingleton(Options.Create(new ChronicleOptions { Telemetry = new Telemetry { MongoDBCommandMetrics = true } }));
            })
            .Build();
        var meter = host.Services.GetRequiredKeyedService<IMeter<MongoDBCommandTelemetry>>(WellKnown.MeterName).ActualMeter;
        using var measurements = new TelemetryMeasurements(meter);
        var manager = host.Services.GetRequiredService<IMongoDBClientManager>();
        if (jobsFirst)
        {
            host.Services.GetRequiredService<IJobsStorage>();
        }

        using var storage = manager.GetClientFor(MongoClientSettings.FromConnectionString(fixture.ConnectionString));
        if (!jobsFirst)
        {
            host.Services.GetRequiredService<IJobsStorage>();
        }

        var orleans = host.Services.GetRequiredService<IMongoClientFactory>().Create("chronicle");
        var databaseName = MongoDBSpecDatabaseNames.New();
        foreach (var client in new[] { storage, orleans })
        {
            var collection = client.GetDatabase(databaseName).GetCollection<BsonDocument>(WellKnownCollectionNames.Administrators);
            await collection.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
            measurements.For(MongoDBCommandTelemetry.CommandDuration)
                .Count(sample => Equals(sample.Tags[MongoDBCommandTelemetry.CommandTag], "find"))
                .ShouldEqual(1);
            measurements.Clear();
        }
    }

    sealed class PingObserver(TelemetryMeasurements measurements)
    {
        int _samplesAtStart;

        public int Completions { get; private set; }

        public int NewSamplesAtCompletion { get; private set; }

        public void Subscribe(ClusterBuilder cluster) => cluster
            .Subscribe<CommandStartedEvent>(started =>
            {
                if (started.CommandName == "ping")
                {
                    _samplesAtStart = Count();
                }
            })
            .Subscribe<CommandSucceededEvent>(succeeded =>
            {
                if (succeeded.CommandName == "ping")
                {
                    Completions++;
                    NewSamplesAtCompletion = Count() - _samplesAtStart;
                }
            });

        int Count() => measurements.For(MongoDBCommandTelemetry.CommandDuration).Length;
    }
}
