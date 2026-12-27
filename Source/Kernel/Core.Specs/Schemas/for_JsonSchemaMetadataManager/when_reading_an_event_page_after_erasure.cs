// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias Client;

using System.Text.Json.Nodes;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Sequences;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;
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
        var protection = new SubjectProtection();
        var erased = await Protect("erased", Guid.NewGuid());
        var liveId = Guid.NewGuid();
        var live = await Protect("live", liveId);
        await protection.Erase("store", "tenant", "erased");
        var events = new[] { await Release("erased", 1, erased), await Release("live", 2, live) };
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

        Task<JsonObject> Protect(string subject, Guid value) => protection.Manager.Apply("store", "tenant", schema, subject, new() { ["value"] = value });

        async Task<AppendedEventResponse> Release(string subject, ulong number, JsonObject stored)
        {
            var released = await protection.Manager.ReleaseReportingErasedProperties("store", "tenant", schema, subject, stored);
            return new()
            {
                Context = new()
                {
                    EventType = new() { Id = "registered", Generation = 1 }, SequenceNumber = number, EventSourceId = subject,
                    EventSourceType = "default", EventStreamType = "all", EventStreamId = "default", CorrelationId = Guid.NewGuid(), Causation = [], CausedBy = new(), Tags = []
                },
                Content = released.Value.ToJsonString(),
                ErasedProperties = [.. released.ErasedPaths]
            };
        }
    }

    public record Registered(Guid Value);
}
