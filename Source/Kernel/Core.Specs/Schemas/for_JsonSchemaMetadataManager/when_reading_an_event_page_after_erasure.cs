// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias Client;

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Sequences;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;
using Cratis.Chronicle.Sequences;
using ProtoBuf.Grpc;
using ClientEventSequence = Client::Cratis.Chronicle.EventSequences.EventSequence;
using ClientEventTypeId = Client::Cratis.Chronicle.Events.EventTypeId;
using ClientEventTypes = Client::Cratis.Chronicle.Events.IEventTypes;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;

public class when_reading_an_event_page_after_erasure : Specification
{
    [Fact]
    async Task should_read_both_the_erased_and_the_live_event()
    {
        using var client = when_releasing_values_for_the_client.CreateClient();
        var schema = when_releasing_values_for_the_client.SchemaFor(typeof(Registered));
        when_releasing_values_for_the_client.Mark(schema.Properties["value"]);
        var fixture = new ClientReleaseFixture(schema);
        var liveId = Guid.NewGuid();
        var erased = await fixture.Store(Payload(Guid.NewGuid()), "erased", 1, erased: true);
        var live = await fixture.Store(Payload(liveId), "live", 2, erased: false);
        var events = (await fixture.ReadForClient(client.Options.JsonSerializerOptions, erased, live))
            .Select(item => new AppendedEventResponse { Context = item.Context.ToContract(), Content = item.Content }).ToArray();
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        var services = Substitute.For<IServices>();
        ((IChronicleServicesAccessor)connection).Services.Returns(services);
        var sequences = Substitute.For<IEventSequences>();
        services.Sequences.Returns(sequences);
        sequences.FromSequenceNumber(Arg.Any<FromSequenceNumberRequest>(), Arg.Any<CallContext>())
            .Returns(QueryResult<IEnumerable<AppendedEventResponse>>.Success(Guid.NewGuid(), events));
        var types = Substitute.For<ClientEventTypes>();
        types.HasFor((ClientEventTypeId)"registered").Returns(true);
        types.GetClrTypeFor((ClientEventTypeId)"registered").Returns(typeof(Registered));
        var sequence = new ClientEventSequence("store", "tenant", "log", connection, types, null!, null!, null!, null!, null!, null!, null!, client.Options.JsonSerializerOptions);

        var page = await sequence.GetFromSequenceNumber(1);

        page.Select(item => ((Registered)item.Content).Value).ShouldEqual([Guid.Empty, liveId]);

        JsonObject Payload(Guid id) => JsonNode.Parse(JsonSerializer.Serialize(new Registered(id), client.Options.JsonSerializerOptions))!.AsObject();
    }

    public record Registered(Guid Value);
}
