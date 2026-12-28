// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events.EventSequences.Migrations;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

public class when_evolving_an_existing_generation : given.additive_evolution_enabled
{
    const string RequiredAddition = """{"type":"object","required":["age"],"properties":{"name":{"type":"string","$comment":"chronicle:json-required"},"age":{"type":"integer"}}}""";
    IReadOnlyList<EventTypeCheckResult> _check;
    IReadOnlyList<EventTypeCheckResult> _reconnectCheck;

    async Task Because()
    {
        var registration = RegistrationWithDefaults(RequiredAddition, ("/properties/age", "42"));
        _check = await _subject.Check("test-store", [registration], _storage);
        await Register(registration);
        _reconnectCheck = await _subject.Check("test-store", [registration], _storage);
        await Register(registration);
        await Register(RequiredAddition);
        await Register(Original);
    }

    [Fact] void should_accept_the_read_only_check() => _check.Single().Accepted.ShouldBeTrue();
    [Fact] void should_report_additive() => _check.Single().Classification.ShouldEqual("Additive");
    [Fact] void should_record_the_negotiated_default() => _definition.Generations.Single().Schema.Properties["age"].Node["default"]!.GetValue<int>().ShouldEqual(42);
    [Fact] void should_preserve_the_existing_property_schema() =>
        _definition.Generations.Single().Schema.Properties["name"].ToJson().ShouldEqual(JsonSchema.FromJson(Original).Properties["name"].ToJson());
    [Fact] void should_store_the_added_property_as_optional() => _definition.Generations.Single().Schema.Validate("""{"name":"Ada"}""").ShouldBeEmpty();
    [Fact] void should_accept_the_reconnecting_new_client() => _reconnectCheck.Single().Accepted.ShouldBeTrue();
    [Fact] void should_classify_the_reconnect_as_compatible() => _reconnectCheck.Single().Classification.ShouldEqual("Tolerated");
    [Fact] void should_write_the_schema_once() => _eventTypesStorage.Received(1).TryReplaceSchema(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration>(), Arg.Any<JsonSchema>(), Arg.Any<JsonSchema>());
    [Fact] void should_evict_every_silo_once() => _eventTypesCacheClient.Received(1).Invalidate(Arg.Any<EventStoreName>(), Arg.Is<EventTypeId>(_ => _.Value == "some-event"));
    [Fact] void should_audit_once() => _systemEventSequence.Received(1).Append(Arg.Any<EventSourceId>(), Arg.Is<EventTypeSchemaEvolved>(_ => _.PreviousSchema.Contains("name") && _.Schema.Contains("age")));
    [Fact] void should_not_start_a_generation_migration() => _systemEventSequence.DidNotReceive().Append(Arg.Any<EventSourceId>(), Arg.Any<EventTypeGenerationAdded>());
    [Fact] void should_not_send_existing_schemas_to_unconditional_registration() => _eventTypesStorage.Received(4).Register(Arg.Is<IEnumerable<EventTypeToRegister>>(_ => _.All(item => !item.Definition.Generations.Any())));
}
