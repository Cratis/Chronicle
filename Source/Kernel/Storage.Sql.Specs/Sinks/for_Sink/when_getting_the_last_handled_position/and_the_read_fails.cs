// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_getting_the_last_handled_position;

public class and_the_read_fails : Specification
{
    readonly InvalidOperationException _failure = new("The database did not answer");
    Sink _sink;
    Exception _exception;

    void Establish()
    {
        var database = Substitute.For<IDatabase>();
        database.ReadModelTable(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<ProjectedColumn>>(), Arg.Any<ConnectionPurpose>(), Arg.Any<SinkProvenanceTarget?>())
            .Returns(Task.FromException<DbContextScope<ReadModelDbContext>>(_failure));
        var definition = new ReadModelDefinition(
            "test-read-model",
            "test_read_models",
            "Test read model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, new JsonSchema() } },
            []);
        _sink = new Sink("test-event-store", "test-namespace", definition, database, new ExpandoObjectConverter(new TypeFormats()), new ReplayingTables());
    }

    async Task Because() => _exception = await Catch.Exception(() => _sink.GetLastHandledPosition(new("counter-1", ArrayIndexers.NoIndexers)));

    [Fact] public void should_let_the_failure_through() => _exception.ShouldEqual(_failure);
}
