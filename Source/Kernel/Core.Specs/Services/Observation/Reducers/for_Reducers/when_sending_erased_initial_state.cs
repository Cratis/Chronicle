// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;

namespace Cratis.Chronicle.Services.Observation.Reducers.for_Reducers;

public class when_sending_erased_initial_state : given.an_observation_stream
{
    readonly TaskCompletionSource<ReducerSubscriberResult> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override IExpandoObjectConverter CreateExpandoObjectConverter() => new ExpandoObjectConverter(new TypeFormats());

    protected override JsonSchema CreateSchema()
    {
        var schema = when_releasing_values_for_the_client.SchemaFor(typeof(State));
        when_releasing_values_for_the_client.Mark(schema.Properties["id"]);
        when_releasing_values_for_the_client.Mark(schema.Properties["date"]);
        return schema;
    }

    void Because()
    {
        var state = new ExpandoObject();
        var properties = (IDictionary<string, object?>)state;
        properties["id"] = string.Empty;
        properties["date"] = string.Empty;
        _deliver(new("partition", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber("registered", 12UL)], state), _completion);
    }

    [Fact]
    void should_send_a_readable_initial_state()
    {
        using var client = when_releasing_values_for_the_client.CreateClient();
        var state = JsonSerializer.Deserialize<State>(_deliveries.Single().InitialState!, client.Options.JsonSerializerOptions)!;
        state.Id.ShouldEqual(Guid.Empty);
        state.Date.ShouldEqual(DateOnly.MinValue);
    }

    public record State(Guid Id, DateOnly Date);
}
