// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_the_last_handled_position;

public class and_the_read_fails : Specification
{
    /// <summary>
    /// Nothing listens on this port, so every read fails. The harness is not disposed, since that would reach for the server.
    /// </summary>
    readonly MongoSinkHarness _harness = new() { ConnectionString = "mongodb://127.0.0.1:1/?serverSelectionTimeoutMS=200&connectTimeoutMS=200" };
    ISink _sink;
    Exception _exception;

    void Establish() => _sink = _harness.CreateSink(new ReadModelDefinition(
        "test-read-model",
        "test_read_models",
        "Test read model",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Reducer,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, new JsonSchema() } },
        []));

    async Task Because() => _exception = await Catch.Exception(() => _sink.GetLastHandledPosition(new("counter-1", ArrayIndexers.NoIndexers)));

    [Fact] public void should_let_the_failure_through() => _exception.ShouldBeOfExactType<TimeoutException>();
}
