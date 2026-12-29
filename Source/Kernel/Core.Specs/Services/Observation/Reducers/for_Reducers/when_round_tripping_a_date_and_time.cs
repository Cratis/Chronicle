// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;

namespace Cratis.Chronicle.Services.Observation.Reducers.for_Reducers;

public class when_round_tripping_a_date_and_time : given.an_observation_stream
{
    static readonly Key _key = new("partition", ArrayIndexers.NoIndexers);
    static readonly TypeFormats _formats = new();
    InMemorySink _sink;
    ReducerPipeline _pipeline;
    IDictionary<string, object?> _stored;
    JsonObject _firstState;

    protected override IExpandoObjectConverter CreateExpandoObjectConverter() => new ExpandoObjectConverter(_formats);

    protected override JsonSchema CreateSchema() => JsonSchema.FromJson("""
        {"type":"object","properties":{"date":{"type":"string","format":"date"},"time":{"type":"string","format":"time"}}}
        """);

    void Establish()
    {
        var schema = CreateSchema();
        var definition = new ReadModelDefinition(
            "model",
            "models",
            "Model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            ReadModelObserverIdentifier.Unspecified,
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);
        _sink = new InMemorySink(definition, _formats);
        var converter = CreateExpandoObjectConverter();
        _sink.Collection[_sink.GetKeyValue(_key)] = converter.ToExpandoObject(JsonNode.Parse("""{"date":"1990-01-02","time":"03:04:05"}""")!.AsObject(), schema);
        var compliance = new ReadModelsCompliance(Substitute.For<IJsonSchemaMetadataManager>(), converter);
        _pipeline = new ReducerPipeline(definition, _sink, new ObjectComparer(), compliance, "store", "namespace", () => Task.CompletedTask);
    }

    async Task Because()
    {
        var appended = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber("registered", 12UL);
        await _pipeline.Reduce(new([appended], _key), Reduce);
        _stored = (await _sink.FindOrDefault(_key))!;
        _firstState = JsonNode.Parse(_deliveries.Single().InitialState!)!.AsObject();
    }

    Task<ReducerSubscriberResult> Reduce(IEnumerable<AppendedEvent> events, ExpandoObject? initial)
    {
        var completion = new TaskCompletionSource<ReducerSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _deliver(new("partition", events, initial), completion);
        _messages.OnNext(new(new(new ReducerResult
        {
            Partition = "partition",
            DeliveryId = _deliveries.Single().DeliveryId,
            State = ObservationState.Success,
            LastSuccessfulObservation = 12,
            ReadModelState = """{"date":"1990-01-03","time":"04:05:06.1200000"}"""
        })));
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData("date", "1990-01-02")]
    [InlineData("time", "03:04:05")]
    void should_send_the_first_state_in_short_form(string property, string expected) => _firstState[property]!.GetValue<string>().ShouldEqual(expected);

    [Fact] void should_store_the_returned_date_as_a_typed_value() => _stored["date"].ShouldEqual(new DateOnly(1990, 1, 3));
    [Fact] void should_store_the_returned_time_as_a_typed_value() => _stored["time"].ShouldEqual(new TimeOnly(4, 5, 6).Add(TimeSpan.FromTicks(1200000)));

    void Destroy() => _sink.Dispose();
}
