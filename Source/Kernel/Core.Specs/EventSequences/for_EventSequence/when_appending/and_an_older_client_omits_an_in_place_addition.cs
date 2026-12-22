// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending;

public class and_an_older_client_omits_an_in_place_addition : given.an_event_sequence
{
    readonly ExpandoObjectConverter _converter = new(new TypeFormats());
    readonly ArrayBufferWriter<byte> _stored = new();
    JsonSchema _evolved;
    AppendResult _result;

    void Establish()
    {
        var original = JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string"}}}""");
        var incoming = JsonSchema.FromJson("""
            {"type":"object","required":["quantity","token"],"properties":{
              "name":{"type":"string"},
              "quantity":{"type":["integer","null"],"default":42},
              "token":{"type":"string","default":"default-token","security":[{"metadataType":"EncryptedSubject","details":""}]}
            }}
            """);
        _evolved = SchemaEvolution.KeepAdditionsOptional(original, incoming);
        _eventTypesStorage.GetFor(_eventType.Id, _eventType.Generation)
            .Returns(new EventTypeSchema(_eventType, EventTypeOwner.Client, EventTypeSource.Code, _evolved));
        _complianceManager.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call => call.Arg<JsonObject>());
        _expandoObjectConverter.ToExpandoObject(Arg.Any<JsonObject>(), Arg.Any<JsonSchema>())
            .Returns(call => _converter.ToExpandoObject(call.Arg<JsonObject>(), call.Arg<JsonSchema>()));
    }

    async Task Because()
    {
        _result = await _eventSequence.Append(
            EventSourceType.Default,
            _eventSourceId,
            EventStreamType.All,
            EventStreamId.Default,
            _eventType,
            new JsonObject { ["name"] = "order", ["quantity"] = null },
            CorrelationId.New(),
            [],
            Identity.System,
            [],
            ConcurrencyScope.None);
        var append = _eventSequenceStorage.ReceivedCalls().Single(_ => _.GetMethodInfo().Name == nameof(IEventSequenceStorage.Append));
        var generations = append.GetArguments().OfType<IDictionary<EventTypeGeneration, ExpandoObject>>().Single();
        await using var writer = new Utf8JsonWriter(_stored);
        _converter.WriteJson(writer, generations[_eventType.Generation], _evolved);
    }

    [Fact] void should_append_the_event() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_not_store_a_plaintext_default_for_the_missing_protected_field() =>
        JsonNode.Parse(_stored.WrittenSpan)!.AsObject().ContainsKey("token").ShouldBeFalse();

    [Fact]
    void should_read_the_explicit_null_instead_of_the_default()
    {
        var read = (IDictionary<string, object?>)_converter.ToExpandoObject(_stored.WrittenMemory, _evolved);
        read["quantity"].ShouldBeNull();
    }
}
