// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Diagnostics;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkFactory;

public class when_projection_generations_are_fenced : Specification
{
    ServiceProvider _services;
    ReadModelDefinition _readModel;
    ISink _dates;
    Exception _text;
    Exception _preflight;

    void Establish()
    {
        // Only the handshake that proves the server can run transactions is needed to construct a fenced sink.
        var readModelDatabase = Substitute.For<IMongoDatabase>();
        readModelDatabase.DatabaseNamespace.Returns(new DatabaseNamespace("read-models"));
        readModelDatabase.RunCommandAsync(Arg.Any<Command<BsonDocument>>(), Arg.Any<ReadPreference>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new BsonDocument("setName", "rs0")));
        var database = Substitute.For<IDatabase>();
        database.GetReadModelDatabase(Arg.Any<Concepts.EventStoreName>(), Arg.Any<Concepts.EventStoreNamespaceName>()).Returns(readModelDatabase);

        var options = new ChronicleOptions
        {
            Features = new() { ProjectionGenerations = true },
            Storage = new() { SchemaMode = SchemaMode.Verify }
        };
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(Options.Create(options))
            .AddSingleton(database)
            .AddSingleton<IStorageAuthorizationDiagnostics, StorageAuthorizationDiagnostics>()
            .BuildServiceProvider();
        _readModel = new(
            "orders",
            "orders",
            "Orders",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            "orders",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
            []);
    }

    async Task Because()
    {
        ISinkFactory factory = new SinkFactory(_services, new TypeFormats());
        var text = _readModel with { TimesOfDay = TimeOfDayFormat.Text };
        _preflight = await Catch.Exception(() => factory.EnsureCanKeepTimesOfDayAsText("store", "namespace", text, SinkName.Default));
        _dates = factory.CreateFor("store", "namespace", _readModel);
        _text = Catch.Exception(() => factory.CreateFor("store", "namespace", text));
    }

    Task Destroy() => _services.DisposeAsync().AsTask();

    [Fact] void should_create_a_sink_storing_dates() => _dates.ShouldBeOfExactType<Sink>();
    [Fact] void should_refuse_generations_before_schema_mode() => _preflight.ShouldBeOfExactType<TimesOfDayAsTextNotSupportedWithProjectionGenerations>();
    [Fact] void should_refuse_times_of_day_as_text() => _text.ShouldBeOfExactType<TimesOfDayAsTextNotSupportedWithProjectionGenerations>();
}
