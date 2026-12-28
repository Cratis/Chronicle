// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;
using Cratis.Chronicle.Storage.InMemory.Events.Constraints;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

[PerFactSpecificationLifecycle] // Each case stores its own events and event types.
public class and_history_contains_erased_claims : for_ReindexConstraintsStep.given.a_closing_constraint_reindex_step
{
    const string Claimed = "Claimed";
    readonly SubjectProtection _protection = new();
    readonly ExpandoObjectConverter _expando = new(new TypeFormats());

    [Theory]
    [InlineData("string", "", "\"private\"", "\"live\"")]
    [InlineData("integer", "int32", "42", "0")]
    [InlineData("boolean", "", "true", "false")]
    [InlineData("string", "guid", "\"6936c08e-530d-4fa7-a642-1aa69fbd2e6f\"", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("string", "date", "\"2026-05-01\"", "\"0001-01-01\"")]
    async Task should_only_claim_for_the_live_subject(string type, string format, string personal, string live)
    {
        var schema = Configure(Claimed, "value", type, format);
        var unique = new UniqueConstraintDefinition("unique", [new(Claimed, ["value"])]);
        _definitions.Clear();
        _definitions.Add(unique);
        _state.Changes = [new(unique.Name, true, [ConstraintChangeType.EventAdded])];
        await Add(Claimed, schema, "value", 0, "erased-one", personal, erase: true);
        await Add(Claimed, schema, "value", 1, "erased-two", personal, erase: true);
        var plaintext = await Add(Claimed, schema, "value", 2, "live", live, erase: false);
        var context = ConstraintPersonalData.ContextFor(_events[2], plaintext, ["value"], []);
        var expected = unique.GetPropertiesAndValues(context).GetValue();

        var reindexed = new UniqueConstraintsStorage();
        _storage.GetEventStore("store").GetNamespace("ns").GetUniqueConstraintsStorage(_state.EventSequenceId).Returns(reindexed);
        await Perform();
        _result.TryGetException(out _).ShouldBeFalse();
        await Verify(reindexed);

        var replayed = new UniqueConstraintsStorage();
        var replay = new ConstraintIndexReplay(
            _eventsStorage,
            replayed,
            _closures,
            new StoredConstraintEventContent("store", "ns", _eventTypes, _metadata, _converter, _schemaCache),
            NullLogger<ConstraintIndexReplay>.Instance,
            [new(unique, EventSequenceNumber.First)],
            new(3));
        var outcome = await replay.Continue();
        outcome.IsCompleted.ShouldBeTrue();
        await Verify(replayed);

        async Task Verify(UniqueConstraintsStorage rows)
        {
            (await rows.GetFor("erased-one", unique)).ShouldBeEmpty();
            (await rows.GetFor("erased-two", unique)).ShouldBeEmpty();
            (await rows.GetFor("live", unique)).Select(value => value.Value).ShouldContainOnly(expected);
        }
    }

    [Fact]
    async Task should_not_resolve_a_closing_scope_from_an_erased_number()
    {
        var schema = Configure("Closed", "period", "integer", "int32");
        await Add("Closed", schema, "period", 0, "erased", "42", erase: true);
        await Perform();

        (await _rows.GetForOwner("closing")).ShouldBeEmpty();
    }

    JsonSchema Configure(EventTypeId eventType, string property, string type, string format)
    {
        var schema = JsonSchema.FromJson($$$$"""{"type":"object","properties":{"{{{{property}}}}":{"type":"{{{{type}}}}","format":"{{{{format}}}}","compliance":[{"metadataType":"PII","details":""}]}}}""");
        _eventTypes.Configure().GetFor(eventType, Arg.Any<EventTypeGeneration?>()).Returns(new EventTypeSchema(new(eventType, 1), EventTypeOwner.Client, EventTypeSource.Code, schema));
        _converter.ToJsonObject(Arg.Any<ExpandoObject>(), schema).Returns(call => _expando.ToJsonObject(call.Arg<ExpandoObject>(), schema));
        _converter.ToExpandoObject(Arg.Any<JsonObject>(), schema).Returns(call => _expando.ToExpandoObject(call.Arg<JsonObject>(), schema));
        _metadata.ReleaseReportingBlankedPaths("store", "ns", schema, Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call => _protection.Manager.ReleaseReportingBlankedPaths("store", "ns", schema, call.Arg<string>(), call.Arg<JsonObject>()));
        return schema;
    }

    async Task<ExpandoObject> Add(EventTypeId type, JsonSchema schema, string property, ulong number, string subject, string json, bool erase)
    {
        var plaintext = new JsonObject { [property] = JsonNode.Parse(json) };
        var stored = await _protection.Manager.Apply("store", "ns", schema, subject, plaintext);
        if (erase) await _protection.Erase("store", "ns", subject);
        var @event = Event(type, number, _expando.ToExpandoObject(stored, schema));
        _events.Add(@event with { Context = @event.Context with { EventSourceId = subject, Subject = subject } });
        return _expando.ToExpandoObject(plaintext, schema);
    }
}
