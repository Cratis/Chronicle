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
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.given;

public class a_reindex_step_with_protected_claims : a_closing_constraint_reindex_step
{
    protected const string FirstPerson = "first-person";
    protected const string SecondPerson = "second-person";
    protected const string SecondValue = "second-value";
    protected UniqueConstraintDefinition _unique = new("unique", [new("Claimed", ["value"])]);
    protected readonly UniqueConstraintsStorage _claims = new();
    private protected readonly SubjectProtection _protection = new();
    private protected readonly Dictionary<string, JsonSchemaMetadataManager> _failingManagers = [];
    readonly ExpandoObjectConverter _expando = new(new TypeFormats());

    async Task Establish()
    {
        _definitions.Clear();
        _definitions.Add(_unique);
        _state.Changes = [new(_unique.Name, true, [ConstraintChangeType.EventAdded])];
        _storage.GetEventStore("store").GetNamespace("ns").GetUniqueConstraintsStorage(_state.EventSequenceId).Returns(_claims);

        var schema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"value":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""");
        _eventTypes.Configure().GetFor("Claimed", Arg.Any<EventTypeGeneration?>()).Returns(new EventTypeSchema(new("Claimed", 1), EventTypeOwner.Client, EventTypeSource.Code, schema));
        _converter.ToJsonObject(Arg.Any<ExpandoObject>(), schema).Returns(call => _expando.ToJsonObject(call.Arg<ExpandoObject>(), schema));
        _converter.ToExpandoObject(Arg.Any<JsonObject>(), schema).Returns(call => _expando.ToExpandoObject(call.Arg<JsonObject>(), schema));
        _metadata.ReleaseReportingBlankedPaths("store", "ns", schema, Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call => ManagerFor(call.ArgAt<string>(3)).ReleaseReportingBlankedPaths("store", "ns", schema, call.ArgAt<string>(3), call.ArgAt<JsonObject>(4)));

        await Add(schema, 0, FirstPerson, "first-value");
        await Add(schema, 1, SecondPerson, SecondValue);
    }

    protected void ScopeTheUniqueConstraint()
    {
        _definitions.Remove(_unique);
        _unique = _unique with { Scope = new(EventSourceType: EventSourceType.Default) };
        _definitions.Add(_unique);
    }

    JsonSchemaMetadataManager ManagerFor(string subject) =>
        _failingManagers.TryGetValue(subject, out var manager) ? manager : _protection.Manager;

    async Task Add(JsonSchema schema, ulong number, string subject, string value)
    {
        var stored = await _protection.Manager.Apply("store", "ns", schema, subject, new JsonObject { ["value"] = value });
        var @event = Event("Claimed", number, _expando.ToExpandoObject(stored, schema));
        _events.Add(@event with { Context = @event.Context with { EventSourceId = subject, Subject = subject } });
    }
}
